using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SlinkyNotes;
using SlinkyNotes.Diagnostics;
using SlinkyNotes.Models;
using SlinkyNotes.Services;
using Windows.ApplicationModel.DataTransfer;

namespace SlinkyNotes.Views
{
    public sealed partial class NotePage : Page
    {
        private const double DefaultFontSize = 14;
        private const double MinFontSize = 10;
        private const double MaxFontSize = 40;

        private readonly Note noteModel;
        private bool suppressEditorChange;

        public ThemeService Theme => ThemeService.Instance;

        /// <summary>Raised after this note's file has been deleted, asking the parent to close this tab.</summary>
        public event EventHandler? RequestClose;

        /// <summary>Used by "Imprimir" in MainWindow.</summary>
        public string NoteText => noteModel.Text;
        public string NoteTitle => noteModel.File?.Name ?? "Sem título";

        /// <summary>Título completo da nota (nome + marcador de não salvo), para o título da janela.</summary>
        public string NoteDisplayName => noteModel.DisplayName;

        public NotePage() : this(new Note()) { }

        public NotePage(Note note)
        {
            noteModel = note;
            this.InitializeComponent();

            // NoteEditor.Text is set here (not x:Bind) and kept in sync via NoteEditor_TextChanged
            // below — a two-way x:Bind on a live-typing TextBox can fight with the caret position
            // on every keystroke, which is exactly the "can only type on one line" symptom.
            suppressEditorChange = true;
            NoteEditor.Text = noteModel.Text;
            suppressEditorChange = false;
            InstallEditorBrushes();
            EditorDiag.Attach(this, NoteEditor);

        }

        /// <summary>
        /// Solta tudo que ancora esta página depois que a aba fecha: o tracking do
        /// x:Bind (a página fica inscrita no ThemeService — singleton vivo — e no
        /// noteModel) e o buffer nativo do TextBox. Chamado por MainWindow.RemoveTab,
        /// o único caminho de fechamento de aba. Sem isso, cada página já criada
        /// permanece alcançável pelo ThemeService e abrir/fechar um arquivo de 10 MB
        /// retém ~105–123 MB por ciclo
        /// (medição: docs/desempenho/PROFILING-MEMORIA-2026-12-11.md).
        /// </summary>
        public void ReleaseForClose()
        {
            Bindings.StopTracking();

            // Libera o buffer nativo do editor de imediato (a string gerenciada
            // morre com o grafo no GC; o TextBox nativo só solta com o Text vazio).
            suppressEditorChange = true;
            NoteEditor.Text = string.Empty;
            suppressEditorChange = false;
        }
        private Visibility PathRowVisibility(string? path) => string.IsNullOrEmpty(path) ? Visibility.Collapsed : Visibility.Visible;

        private void NoteEditor_KeyUp(object sender, KeyRoutedEventArgs e) => UpdateEditorStatus();

        /// <summary>
        /// Tab inside the editor inserts indentation instead of moving keyboard focus to
        /// the next control (the TextBox default), which made typing code impossible.
        /// Shift+Tab is left untouched so keyboard-only users can still leave the editor.
        /// SelectedText is used (not Text) so the TextBox keeps its native undo history.
        /// </summary>
        private void NoteEditor_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != Windows.System.VirtualKey.Tab)
            {
                return;
            }

            var shift = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(
                Windows.System.VirtualKey.Shift);
            if ((shift & Windows.UI.Core.CoreVirtualKeyStates.Down) == Windows.UI.Core.CoreVirtualKeyStates.Down)
            {
                return;
            }

            var caret = NoteEditor.SelectionStart;
            NoteEditor.SelectedText = "\t";
            // Setting SelectedText leaves the inserted text selected in the WinUI
            // TextBox; place the caret right after it so Tab produces clean indentation
            // instead of a selected block on every press.
            NoteEditor.Select(caret + 1, 0);
            e.Handled = true;
        }

        /// <summary>
        /// Barra de status do editor (Ln/Col, encoding, EOL, contagem de caracteres).
        /// Para documentos acima de 2 MB omite Ln/Col: contar linhas por tecla seria
        /// O(n); a contagem usa string.Length e custa O(1), então permanece sempre.
        /// </summary>
        private void UpdateEditorStatus()
        {
            var encoding = TextFileCodec.EncodingLabel(noteModel.EncodingKind);
            var eol = TextFileCodec.LineEndingLabel(noteModel.LineEnding);
            var caracteres = NoteEditor.Text.Length.ToString("N0");

            if (noteModel.Text.Length > 2_000_000)
            {
                EditorStatus.Text = $"{encoding} · {eol} · {caracteres} caracteres";
                return;
            }

            var texto = NoteEditor.Text;
            var caret = Math.Min(NoteEditor.SelectionStart, texto.Length);
            int ln = 1;
            int ultimaQuebra = -1;
            for (int i = 0; i < caret && i < texto.Length; i++)
            {
                if (texto[i] == '\r') { ln++; ultimaQuebra = i; }
            }
            int col = caret - ultimaQuebra;
            EditorStatus.Text = $"Ln {ln}, Col {col} · {encoding} · {eol} · {caracteres} caracteres";
        }

        private void NoteEditor_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateEditorStatus();
            if (suppressEditorChange)
            {
                return;
            }

            noteModel.Text = NoteEditor.Text;
        }

        /// <summary>
        /// Movimentos de caret sem mudanca de texto (clique de mouse entre linhas,
        /// setas, selecao) nao disparam TextChanged nem GotFocus com o editor ja
        /// focado, entao Ln/Col ficava desatualizado. SelectionChanged cobre todo
        /// movimento de caret; UpdateEditorStatus e O(1) para documentos &gt; 2 MB.
        /// </summary>
        private void NoteEditor_SelectionChanged(object sender, RoutedEventArgs e) => UpdateEditorStatus();

        /// <summary>Texto atual da barra de status; interno para os UITests.</summary>
        internal string EditorStatusText => EditorStatus.Text;

        /// <summary>
        /// Restores a visible focus indicator for keyboard (Tab) navigation only — the
        /// TextControlBorderBrushFocused override above intentionally silences it for clicks
        /// (see NotePageRoot_Tapped), but a Tab-only user still needs to see where focus is.
        /// The indicator is a dedicated Rectangle because the TextBox visual states override
        /// BorderBrush/BorderThickness set on the control itself while it is focused.
        /// </summary>
        private void NoteEditor_GotFocus(object sender, RoutedEventArgs e)
        {
            FocusUnderline.Visibility = NoteEditor.FocusState == FocusState.Keyboard
                ? Visibility.Visible
                : Visibility.Collapsed;
            UpdateEditorStatus();
        }

        private void NoteEditor_LostFocus(object sender, RoutedEventArgs e)
        {
            FocusUnderline.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// Sem unsubscribe: o TabView desanexa o conteudo de uma aba ao deselectar e
        /// reanexa ao selecionar, entao Loaded dispara a cada troca de aba. Focar aqui
        /// deixa o editor pronto para digitar sem clique extra (mesmo comportamento de
        /// criar aba nova).
        /// </summary>
        private void NotePage_Loaded(object sender, RoutedEventArgs e) => FocusEditorForTabActivation();

        /// <summary>
        /// Focus for tab activation (new tab or tab switch) without moving the caret.
        /// Skips while the find bar is open so its text box keeps the focus.
        /// </summary>
        public void FocusEditorForTabActivation()
        {
            if (FindBar.Visibility != Visibility.Visible)
            {
                NoteEditor.Focus(FocusState.Programmatic);
            }
        }

        // ----- Fallback focus for taps outside the editor -----------------

        /// <summary>
        /// The TextBox owns every tap inside its bounds. This is important both for existing
        /// newline-created lines and for the visual area below the only line, which is not a
        /// real document line. Only a tap outside the editor gets the page-level fallback.
        /// </summary>
        private void NotePageRoot_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var source = e.OriginalSource as DependencyObject;
            bool tappedInsideEditor = source is not null && IsDescendantOf(source, NoteEditor);
            bool tappedInsideFindBar = source is not null && IsDescendantOf(source, FindBar);
            var position = e.GetPosition(NoteEditor);
            bool withinEditorBounds = EditorTapRouting.IsWithinEditorBounds(
                position.X,
                position.Y,
                NoteEditor.ActualWidth,
                NoteEditor.ActualHeight);
            EditorDiag.Routing("enter", tappedInsideEditor, tappedInsideFindBar, withinEditorBounds, NoteEditor);

            if (EditorTapRouting.ShouldPreserveNativeHandling(tappedInsideEditor, tappedInsideFindBar))
            {
                EditorDiag.Routing("preserve-native", tappedInsideEditor, tappedInsideFindBar, withinEditorBounds, NoteEditor);
                return;
            }

            if (withinEditorBounds)
            {
                // The point is inside the editor surface but did not resolve to a text
                // descendant (for example, visual space below the last logical line). Keep
                // the existing valid caret and restore focus without inventing a line or
                // moving the caret to the end of the document.
                NoteEditor.Focus(FocusState.Pointer);
                EditorDiag.Routing("focus-without-selection-change", tappedInsideEditor, tappedInsideFindBar, withinEditorBounds, NoteEditor);
                return;
            }

            NoteEditor.Focus(FocusState.Pointer);
            int end = NoteEditor.Text.Length;
            NoteEditor.Select(end, 0);
            EditorDiag.Routing("fallback-select-end", tappedInsideEditor, tappedInsideFindBar, withinEditorBounds, NoteEditor);
        }

        /// <summary>
        /// Keeps the current valid caret when the click lands in visual space that is
        /// outside the collapsed native TextBox surface. It intentionally does not select
        /// or create a line; the document remains unchanged.
        /// </summary>
        public void FocusEditorWithoutMovingCaret()
        {
            NoteEditor.Focus(FocusState.Pointer);
        }

        /// <summary>
        /// Installs, once, the TextBox template's own brushes pointing at ThemeService's
        /// stable instances (the direct colors are already covered by the x:Bind
        /// OneWay bindings in the XAML). The template has separate PointerOver/Focused
        /// brushes, so setting only TextBox.Background would still leave a
        /// system-colored hover surface; because the brushes are never replaced, this
        /// one install covers every later theme change.
        /// </summary>
        private void InstallEditorBrushes()
        {
            NoteEditor.Resources["TextControlBackground"] = Theme.Background;
            NoteEditor.Resources["TextControlBackgroundPointerOver"] = Theme.Background;
            NoteEditor.Resources["TextControlBackgroundFocused"] = Theme.Background;
            NoteEditor.Resources["TextControlBackgroundDisabled"] = Theme.Background;
            NoteEditor.Resources["TextControlForegroundPointerOver"] = Theme.Foreground;
        }

        private static bool IsDescendantOf(DependencyObject element, DependencyObject ancestor)
        {
            var current = element;
            while (current is not null)
            {
                if (ReferenceEquals(current, ancestor))
                {
                    return true;
                }
                current = VisualTreeHelper.GetParent(current);
            }
            return false;
        }

        // ----- Save / Delete (called from the "Arquivo" menu) ------------------------------

        public async Task SaveAsync()
        {
            if (!await noteModel.SaveAsync() && noteModel.LastError is string error)
            {
                await ShowErrorAsync("Não foi possível salvar", error);
            }
        }

        public async Task SaveAsAsync()
        {
            if (!await noteModel.SaveAsAsync() && noteModel.LastError is string error)
            {
                await ShowErrorAsync("Não foi possível salvar", error);
            }
        }

        public async Task DeleteFileAsync()
        {
            var file = noteModel.File;

            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = "Excluir arquivo",
                Content = file is null
                    ? "Esta nota ainda não foi salva em disco. Fechar mesmo assim?"
                    : $"Isso vai apagar \"{file.Name}\" do disco definitivamente. Continuar?",
                PrimaryButtonText = "Excluir",
                CloseButtonText = "Cancelar",
                DefaultButton = ContentDialogButton.Close,
                RequestedTheme = Theme.ElementTheme
            };

            var result = await DialogCoordinator.ShowAsync(dialog, Theme.ElementTheme);
            if (result is not ContentDialogResult.Primary)
            {
                return;
            }

            if (!await noteModel.DeleteAsync())
            {
                await ShowErrorAsync("Não foi possível excluir", noteModel.LastError ?? "Erro desconhecido.");
                return;
            }

            RequestClose?.Invoke(this, EventArgs.Empty);
        }

        private async Task ShowErrorAsync(string title, string message)
        {
            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = title,
                Content = message,
                CloseButtonText = "OK",
                RequestedTheme = Theme.ElementTheme
            };
            await DialogCoordinator.ShowAsync(dialog, Theme.ElementTheme);
        }

        // ----- Edit menu operations (called from MainWindow's "Editar" menu) ------------------------------

        public void Undo()
        {
            if (NoteEditor.CanUndo)
            {
                NoteEditor.Undo();
            }
        }

        public void Redo()
        {
            if (NoteEditor.CanRedo)
            {
                NoteEditor.Redo();
            }
        }

        public void Copy()
        {
            if (string.IsNullOrEmpty(NoteEditor.SelectedText))
            {
                return;
            }

            var dataPackage = new DataPackage();
            dataPackage.SetText(NoteEditor.SelectedText);
            Clipboard.SetContent(dataPackage);
        }

        public void Cut()
        {
            if (string.IsNullOrEmpty(NoteEditor.SelectedText))
            {
                return;
            }

            var dataPackage = new DataPackage();
            dataPackage.SetText(NoteEditor.SelectedText);
            Clipboard.SetContent(dataPackage);
            NoteEditor.SelectedText = string.Empty;
        }

        public async Task Paste()
        {
            try
            {
                var dataPackageView = Clipboard.GetContent();
                if (!dataPackageView.Contains(StandardDataFormats.Text))
                {
                    return;
                }

                var text = await dataPackageView.GetTextAsync();
                NoteEditor.SelectedText = text;
            }
            catch
            {
                // Clipboard é recurso compartilhado e best-effort: falha aqui
                // não deve travar o editor (ver auditoria de estática A1).
            }
        }

        public void DeleteSelection() => NoteEditor.SelectedText = string.Empty;

        public void SelectAllText() => NoteEditor.SelectAll();

        // ----- Zoom ------------------------------

        public void ZoomIn() => ApplyFontSize(NoteEditor.FontSize + 2);

        public void ZoomOut() => ApplyFontSize(NoteEditor.FontSize - 2);

        public void ResetZoom() => ApplyFontSize(DefaultFontSize);

        private void ApplyFontSize(double size)
        {
            size = Math.Clamp(size, MinFontSize, MaxFontSize);
            NoteEditor.FontSize = size;
        }

        // ----- Localizar / Localizar e substituir ------------------------------

        /// <summary>Opens the find bar (and the replace row, if requested).</summary>
        public void OpenFindBar(bool withReplace)
        {
            FindBar.Visibility = Visibility.Visible;
            ReplaceRow.Visibility = withReplace ? Visibility.Visible : Visibility.Collapsed;

            if (!string.IsNullOrEmpty(NoteEditor.SelectedText))
            {
                FindTextBox.Text = NoteEditor.SelectedText;
            }

            FindTextBox.Focus(FocusState.Programmatic);
            FindTextBox.SelectAll();
            UpdateFindStatus();
        }

        private void CloseFindBar_Click(object sender, RoutedEventArgs e) => CloseFindBar();

        private void CloseFindBar()
        {
            FindBar.Visibility = Visibility.Collapsed;
            NoteEditor.Focus(FocusState.Programmatic);
        }

        private void FindBar_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                FindNextFrom(NoteEditor.SelectionStart + NoteEditor.SelectionLength, forward: true);
                e.Handled = true;
            }
            else if (e.Key == Windows.System.VirtualKey.Escape)
            {
                CloseFindBar();
                e.Handled = true;
            }
        }

        private void FindTextBox_TextChanged(object sender, TextChangedEventArgs e) => FindNextFrom(0, forward: true, focusEditor: false);

        private void FindOption_Changed(object sender, RoutedEventArgs e) => FindNextFrom(0, forward: true, focusEditor: false);

        private void FindNext_Click(object sender, RoutedEventArgs e) =>
            FindNextFrom(NoteEditor.SelectionStart + NoteEditor.SelectionLength, forward: true);

        private void FindPrevious_Click(object sender, RoutedEventArgs e) =>
            FindNextFrom(NoteEditor.SelectionStart - 1, forward: false);

        private void FindNextFrom(int fromIndex, bool forward, bool focusEditor = true)
        {
            var term = FindTextBox.Text;
            if (string.IsNullOrEmpty(term))
            {
                FindStatusText.Text = string.Empty;
                return;
            }

            var comparison = MatchCaseCheckBox.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var text = NoteEditor.Text;
            int index;

            index = TextSearch.FindNextIndex(text, term, fromIndex, forward, comparison);

            if (index < 0)
            {
                FindStatusText.Text = "Não encontrado";
                return;
            }

            if (focusEditor)
            {
                NoteEditor.Focus(FocusState.Programmatic);
            }
            NoteEditor.Select(index, term.Length);
            UpdateFindStatus();
        }

        private void UpdateFindStatus()
        {
            var term = FindTextBox.Text;
            if (string.IsNullOrEmpty(term))
            {
                FindStatusText.Text = string.Empty;
                return;
            }

            var comparison = MatchCaseCheckBox.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int count = TextSearch.CountOccurrences(NoteEditor.Text, term, comparison);
            FindStatusText.Text = count == 0 ? "Não encontrado" : $"{count} ocorrência(s)";
        }

        private void Replace_Click(object sender, RoutedEventArgs e)
        {
            var term = FindTextBox.Text;
            if (string.IsNullOrEmpty(term)) return;

            var comparison = MatchCaseCheckBox.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

            if (NoteEditor.SelectionLength == term.Length &&
                string.Equals(NoteEditor.SelectedText, term, comparison))
            {
                int start = NoteEditor.SelectionStart;
                var replacement = ReplaceTextBox.Text;
                NoteEditor.SelectedText = replacement;
                FindNextFrom(start + replacement.Length, forward: true);
            }
            else
            {
                FindNextFrom(NoteEditor.SelectionStart, forward: true);
            }
        }

        private void ReplaceAll_Click(object sender, RoutedEventArgs e)
        {
            var term = FindTextBox.Text;
            if (string.IsNullOrEmpty(term)) return;

            var comparison = MatchCaseCheckBox.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var replacement = ReplaceTextBox.Text;

            // Aplicar de trás para frente via SelectedText preserva o undo nativo do
            // TextBox; atribuir Text = resultado zeraria o histórico (Ctrl+Z inútil).
            var positions = TextSearch.FindAll(NoteEditor.Text, term, comparison);
            if (positions.Count == 0)
            {
                FindStatusText.Text = "Não encontrado";
                return;
            }

            for (int i = positions.Count - 1; i >= 0; i--)
            {
                NoteEditor.Select(positions[i], term.Length);
                NoteEditor.SelectedText = replacement;
            }

            FindStatusText.Text = $"{positions.Count} substituição(ões) feita(s)";
        }
    }
}

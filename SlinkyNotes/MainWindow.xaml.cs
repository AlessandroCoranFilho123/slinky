using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Printing;
using SlinkyNotes.Models;
using SlinkyNotes.Services;
using SlinkyNotes.Views;
using Windows.Graphics.Printing;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI;

namespace SlinkyNotes
{
    public sealed partial class MainWindow : Window
    {
        public ThemeService Theme => ThemeService.Instance;

        // ----- Printing state -----------------------------------------------------------
        private PrintDocument? printDocument;
        private IPrintDocumentSource? printDocumentSource;
        private readonly List<UIElement> printPreviewPages = new();
        private string printContentText = string.Empty;
        private string printContentTitle = "Slinky Notes";
        private PrintSettings currentPrintSettings = new();
        private bool closeConfirmed;
        private bool closePromptOpen;
        private bool startupRestorationInProgress = true;

        private sealed class PrintSettings
        {
            public bool Landscape;
            public double MarginInches = 1.0;
            public double ScalePercent = 100.0;
        }

        public MainWindow()
        {
            this.InitializeComponent();
            AddMainKeyboardAccelerators();
            WindowIconService.Apply(this);
            AppWindow.Closing += MainAppWindow_Closing;

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);

            ThemeService.Instance.ThemeChanged += ThemeService_ThemeChanged;
            NotesTabView.SelectionChanged += NotesTabView_SelectionChanged;
            Closed += MainWindow_Closed;
            // Another instance of the app may have changed the shared theme while this
            // window was in the background; re-read it when the window is activated —
            // the moment a stale theme would actually be visible.
            Activated += (s, e) =>
            {
                if (e.WindowActivationState != WindowActivationState.Deactivated)
                {
                    ThemeService.Instance.RefreshFromStorage();
                }
            };
            InstallTabBrushesOnce();
            ApplyElementTheme();

            // The TabViewListView template animates every tab added/removed
            // (AddDeleteThemeTransition, ContentThemeTransition, ReorderThemeTransition,
            // EntranceThemeTransition), which is what delayed the new tab from
            // click to visible/selected. Tabs are a plain list here: no animation.
            NotesTabView.ApplyTemplate();
            DisableTabStripAnimations();
            NotesTabView.Loaded += (s, e) => DisableTabStripAnimations();

            try
            {
                RegisterForPrinting();
            }
            catch
            {
                // Printing just won't be available in this environment; the rest of the app still works.
            }

            // The initial blank note is created after session/recovery restoration,
            // and only when no file came in on the launch (see RootGrid_Loaded).
            // Creating it here would leave an extra empty tab on every restored session.
        }

        private void AddMainKeyboardAccelerators()
        {
            // Windows.System.VirtualKey does not expose names for the main keyboard
            // '+'/'-' OEM scan codes in the SDK used by the XAML compiler. Their
            // documented virtual-key values are 0xBB and 0xBD, so add them at runtime
            // while retaining Add/Subtract for numeric-keypad users.
            var plus = new KeyboardAccelerator
            {
                Key = (VirtualKey)0xBB,
                Modifiers = VirtualKeyModifiers.Control
            };
            plus.Invoked += ZoomInAccelerator_Invoked;

            var minus = new KeyboardAccelerator
            {
                Key = (VirtualKey)0xBD,
                Modifiers = VirtualKeyModifiers.Control
            };
            minus.Invoked += ZoomOutAccelerator_Invoked;

            RootGrid.KeyboardAccelerators.Add(plus);
            RootGrid.KeyboardAccelerators.Add(minus);
        }

        private void ApplyElementTheme()
        {
            if (this.Content is FrameworkElement root)
            {
                root.RequestedTheme = ThemeService.Instance.ElementTheme;
            }

            if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
            {
                var buttonColor = ThemeService.Instance.ElementTheme == ElementTheme.Light ? Colors.Black : Colors.White;
                // Caption buttons keep drawing over the app-drawn title bar, so their
                // backgrounds must be transparent and the hover/pressed tints must
                // contrast with the ACTIVE palette — otherwise they follow the system
                // theme and a dark Windows leaves dark hover boxes on the light title bar.
                var hoverTint = ThemeService.Instance.ElementTheme == ElementTheme.Light
                    ? Windows.UI.Color.FromArgb(26, 0, 0, 0)
                    : Windows.UI.Color.FromArgb(26, 255, 255, 255);
                var pressedTint = ThemeService.Instance.ElementTheme == ElementTheme.Light
                    ? Windows.UI.Color.FromArgb(51, 0, 0, 0)
                    : Windows.UI.Color.FromArgb(51, 255, 255, 255);
                AppWindow.TitleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
                AppWindow.TitleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
                AppWindow.TitleBar.ButtonForegroundColor = buttonColor;
                AppWindow.TitleBar.ButtonHoverForegroundColor = buttonColor;
                AppWindow.TitleBar.ButtonPressedForegroundColor = buttonColor;
                AppWindow.TitleBar.ButtonHoverBackgroundColor = hoverTint;
                AppWindow.TitleBar.ButtonPressedBackgroundColor = pressedTint;
            }
        }

        private void ThemeService_ThemeChanged(object? sender, EventArgs e) => ApplyElementTheme();

        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            ThemeService.Instance.ThemeChanged -= ThemeService_ThemeChanged;
            Closed -= MainWindow_Closed;
        }

        /// <summary>
        /// Writes every color resource the TabView/TabViewItem templates consume (see
        /// RecursosDeCorAba) ONCE, all pointing at ThemeService's stable brush instances.
        /// The "+" button lives in the TabView template OUTSIDE every tab item, so the
        /// override must sit at TabView scope. Because the brushes themselves are never
        /// replaced — ThemeService mutates their Color — this single install covers
        /// every theme change and every tab materialized before or after it, in any
        /// swap order; no per-tab re-application or RequestedTheme nudge is needed.
        /// </summary>
        private void InstallTabBrushesOnce()
        {
            var theme = ThemeService.Instance;
            foreach (var (key, role) in RecursosDeCorAba)
            {
                NotesTabView.Resources[key] = role switch
                {
                    1 => theme.Background,
                    2 => theme.Foreground,
                    3 => theme.Accent,
                    4 => theme.Selection,
                    5 => theme.Hover,
                    6 => theme.ControlHover,
                    _ => theme.Surface
                };
            }
        }

        /// <summary>
        /// Every color resource the TabView/TabViewItem templates consume (WinUI 1.8
        /// generic.xaml), mapped to the palette role it consumes: 0 = Surface,
        /// 1 = Background (app background; no longer the tab hover), 2 = Foreground,
        /// 3 = Accent, 4 = Selection (selected tab fill), 5 = Hover (unselected tab
        /// hover), 6 = ControlHover ("x"/"+" button hover). Lightness order:
        /// ControlHover &gt; Hover &gt; Selection.
        /// Covering ALL of them is required: the WinUI defaults for states we do not
        /// override resolve to system accent colors (the blue hover/selection flashes
        /// reported in dark mode).
        /// </summary>
        private static readonly (string Key, byte Role)[] RecursosDeCorAba = new (string Key, byte Role)[]
        {
        ("ListViewItemBackground", 0),
        ("ListViewItemBackgroundPointerOver", 1),
        ("ListViewItemBackgroundPressed", 1),
        ("ListViewItemBackgroundSelected", 1),
        ("ListViewItemBackgroundSelectedDisabled", 0),
        ("ListViewItemBackgroundSelectedPointerOver", 1),
        ("ListViewItemBackgroundSelectedPressed", 1),
        ("ListViewItemBorderBackground", 0),
        ("ListViewItemCheckBoxBorderBrush", 0),
        ("ListViewItemCheckBoxBrush", 0),
        ("ListViewItemCheckBoxDisabledBorderBrush", 0),
        ("ListViewItemCheckBoxDisabledBrush", 0),
        ("ListViewItemCheckBoxPointerOverBorderBrush", 0),
        ("ListViewItemCheckBoxPointerOverBrush", 1),
        ("ListViewItemCheckBoxPressedBorderBrush", 0),
        ("ListViewItemCheckBoxPressedBrush", 1),
        ("ListViewItemCheckBoxSelectedBrush", 1),
        ("ListViewItemCheckBoxSelectedDisabledBrush", 1),
        ("ListViewItemCheckBoxSelectedPointerOverBrush", 1),
        ("ListViewItemCheckBoxSelectedPressedBrush", 1),
        ("ListViewItemCheckBrush", 0),
        ("ListViewItemCheckDisabledBrush", 0),
        ("ListViewItemCheckPressedBrush", 1),
        ("ListViewItemDragBackground", 1),
        ("ListViewItemDragForeground", 2),
        ("ListViewItemFocusBorderBrush", 0),
        ("ListViewItemFocusSecondaryBorderBrush", 0),
        ("ListViewItemFocusVisualPrimaryBrush", 0),
        ("ListViewItemFocusVisualSecondaryBrush", 0),
        ("ListViewItemForeground", 2),
        ("ListViewItemForegroundPointerOver", 2),
        ("ListViewItemForegroundPressed", 2),
        ("ListViewItemForegroundSelected", 2),
        ("ListViewItemForegroundSelectedPointerOver", 2),
        ("ListViewItemForegroundSelectedPressed", 2),
        ("ListViewItemMultiArrangeOverlayTextBackground", 0),
        ("ListViewItemMultiArrangeOverlayTextBorder", 0),
        ("ListViewItemPlaceholderBackground", 0),
        ("ListViewItemRevealBackground", 0),
        ("ListViewItemRevealBackgroundPointerOver", 1),
        ("ListViewItemRevealBackgroundPressed", 1),
        ("ListViewItemRevealBackgroundSelected", 1),
        ("ListViewItemRevealBackgroundSelectedPointerOver", 1),
        ("ListViewItemRevealBackgroundSelectedPressed", 1),
        ("ListViewItemRevealBorderBrush", 0),
        ("ListViewItemRevealBorderBrushPointerOver", 0),
        ("ListViewItemRevealBorderBrushPressed", 0),
        ("ListViewItemRevealPlaceholderBackground", 0),
        ("ListViewItemSelectionIndicatorBrush", 3),
        ("ListViewItemSelectionIndicatorDisabledBrush", 3),
        ("ListViewItemSelectionIndicatorPointerOverBrush", 3),
        ("ListViewItemSelectionIndicatorPressedBrush", 3),
        ("TabViewBackground", 0),
        ("TabViewBorderBrush", 0),
        ("TabViewButtonBackground", 0),
        ("TabViewButtonBackgroundActiveTab", 0),
        ("TabViewButtonBackgroundDisabled", 0),
        ("TabViewButtonBackgroundPointerOver", 6),
        ("TabViewButtonBackgroundPressed", 6),
        ("TabViewButtonBorderBrush", 0),
        ("TabViewButtonBorderBrushDisabled", 0),
        ("TabViewButtonBorderBrushPointerOver", 0),
        ("TabViewButtonBorderBrushPressed", 0),
        ("TabViewButtonForeground", 2),
        ("TabViewButtonForegroundActiveTab", 2),
        ("TabViewButtonForegroundDisabled", 2),
        ("TabViewButtonForegroundPointerOver", 2),
        ("TabViewButtonForegroundPressed", 2),
        ("TabViewItemBorderBrush", 0),
        ("TabViewItemHeaderBackground", 0),
        ("TabViewItemHeaderBackgroundDisabled", 0),
        ("TabViewItemHeaderBackgroundPointerOver", 5),
        ("TabViewItemHeaderBackgroundPressed", 5),
        ("TabViewItemHeaderBackgroundSelected", 4),
        ("TabViewItemHeaderCloseButtonBackground", 0),
        ("TabViewItemHeaderCloseButtonBackgroundPointerOver", 6),
        ("TabViewItemHeaderCloseButtonBackgroundPressed", 6),
        ("TabViewItemHeaderCloseButtonBorderBrush", 0),
        ("TabViewItemHeaderCloseButtonBorderBrushDisabled", 0),
        ("TabViewItemHeaderCloseButtonBorderBrushPointerOver", 0),
        ("TabViewItemHeaderCloseButtonBorderBrushPressed", 0),
        ("TabViewItemHeaderCloseButtonBorderBrushSelected", 0),
        ("TabViewItemHeaderCloseButtonForeground", 2),
        ("TabViewItemHeaderCloseButtonForegroundPointerOver", 2),
        ("TabViewItemHeaderCloseButtonForegroundPressed", 2),
        ("TabViewItemHeaderDisabledCloseButtonBackground", 0),
        ("TabViewItemHeaderDisabledCloseButtonForeground", 2),
        ("TabViewItemHeaderDragBackground", 1),
        ("TabViewItemHeaderForeground", 2),
        ("TabViewItemHeaderForegroundDisabled", 2),
        ("TabViewItemHeaderForegroundPointerOver", 2),
        ("TabViewItemHeaderForegroundPressed", 2),
        ("TabViewItemHeaderForegroundSelected", 2),
        ("TabViewItemHeaderPointerOverCloseButtonBackground", 5),
        ("TabViewItemHeaderPointerOverCloseButtonForeground", 2),
        ("TabViewItemHeaderPressedCloseButtonBackground", 5),
        ("TabViewItemHeaderPressedCloseButtonForeground", 2),
        // The Selected/PointerOverSelected/PressedSelected states set the close
        // button to this key; it must match the selected tab fill (Selection) so
        // the "x" blends with the header instead of painting a permanent box.
        ("TabViewItemHeaderSelectedCloseButtonBackground", 4),
        ("TabViewItemHeaderSelectedCloseButtonForeground", 2),
        ("TabViewItemIconForeground", 2),
        ("TabViewItemIconForegroundDisabled", 2),
        ("TabViewItemIconForegroundPointerOver", 2),
        ("TabViewItemIconForegroundPressed", 2),
        ("TabViewItemIconForegroundSelected", 2),
        ("TabViewItemSeparator", 0),
        ("TabViewScrollButtonBackground", 0),
        ("TabViewScrollButtonBackgroundDisabled", 0),
        ("TabViewScrollButtonBackgroundPointerOver", 1),
        ("TabViewScrollButtonBackgroundPressed", 1),
        ("TabViewScrollButtonBorderBrush", 0),
        ("TabViewScrollButtonBorderBrushDisabled", 0),
        ("TabViewScrollButtonBorderBrushPointerOver", 0),
        ("TabViewScrollButtonBorderBrushPressed", 0),
        ("TabViewScrollButtonForeground", 2),
        ("TabViewScrollButtonForegroundDisabled", 2),
        ("TabViewScrollButtonForegroundPointerOver", 2),
        ("TabViewScrollButtonForegroundPressed", 2),
        };

        /// <summary>
        /// Clears the tab list's item container transitions. The WinUI TabViewListView
        /// template animates every added/removed/reordered tab (AddDelete, Content,
        /// Reorder and Entrance theme transitions); while they run, a new tab is not
        /// yet visible/selected, which is the click-to-tab delay. The tab strip is a
        /// plain list here, so the animations are dropped entirely.
        /// </summary>
        private void DisableTabStripAnimations()
        {
            if (FindDescendant<ListView>(NotesTabView) is ListView tabList
                && tabList.ItemContainerTransitions.Count > 0)
            {
                tabList.ItemContainerTransitions = new TransitionCollection();
            }
        }

        private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T match)
                {
                    return match;
                }
                if (FindDescendant<T>(child) is T nested)
                {
                    return nested;
                }
            }
            return null;
        }

        // ----- Startup: crash recovery, session restore, recent files ----------------

        private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
        {
            RootGrid.Loaded -= RootGrid_Loaded; // only run this once, at startup

            try
            {
                var recoveredPaths = await CheckForRecoverableNotesAsync();
                await RestoreSessionAsync(recoveredPaths);
                await RefreshRecentFilesMenuAsync();

            }
            finally
            {
                startupRestorationInProgress = false;
                await RefreshSessionAsync();

                // Documento(s) recebido(s) na ativação (associação de arquivos /
                // "Abrir com"), abertos antes da decisão sobre a aba em branco:
                // abrir um arquivo específico não deve vir com uma aba vazia junto.
                if (PendingLaunchPath is not null)
                {
                    var caminho = PendingLaunchPath;
                    PendingLaunchPath = null;
                    await OpenPathAsync(caminho);
                }
                foreach (var caminho in pendingExternalOpens)
                {
                    await OpenPathAsync(caminho);
                }
                pendingExternalOpens.Clear();

                // The blank note only exists when nothing else opened: no session
                // restore, no recovery, no launch file. It also covers a launch
                // file that failed to open, so the window is never empty.
                if (NotesTabView.TabItems.Count == 0)
                {
                    AddNoteTab(new Note());
                }

                UpdateWindowTitle();
            }
        }

        /// <summary>
        /// The TabView can measure a single-line note to its content height. In that state,
        /// the blank area below the first line belongs to the window rather than to NotePage,
        /// so the page-level tap handler cannot receive it. Preserve the editor's valid caret
        /// when that window-level surface is clicked, without inventing a document line.
        /// </summary>
        private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            PreserveEditorFocusForWindowSurface(e.OriginalSource as DependencyObject);
        }

        private void RootGrid_Tapped(object sender, TappedRoutedEventArgs e)
        {
            PreserveEditorFocusForWindowSurface(e.OriginalSource as DependencyObject);
        }

        private void PreserveEditorFocusForWindowSurface(DependencyObject? source)
        {
            var activePage = GetActiveNotePage();

            if (source is null || activePage is null ||
                IsDescendantOf(source, NotesTabView) ||
                IsDescendantOf(source, MainMenuBar) ||
                IsDescendantOf(source, AppTitleBar) ||
                IsDescendantOf(source, activePage))
            {
                return;
            }

            activePage.FocusEditorWithoutMovingCaret();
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

        /// <summary>Returns the file paths (if any) that were just restored, so session-restore can skip re-opening the same files stale.</summary>
        private async Task<HashSet<string>> CheckForRecoverableNotesAsync()
        {
            var recoveredPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var leftovers = await RecoveryService.FindLeftoverSnapshotsAsync();

            if (leftovers.Count == 0)
            {
                return recoveredPaths;
            }

            var dialog = new ContentDialog
            {
                XamlRoot = this.Content.XamlRoot,
                Title = "Notas não salvas encontradas",
                Content = $"O Slinky Notes parece ter sido fechado sem salvar {leftovers.Count} nota(s) da última vez. Restaurar o conteúdo?",
                PrimaryButtonText = "Restaurar",
                SecondaryButtonText = "Descartar",
                CloseButtonText = "Decidir depois",
                DefaultButton = ContentDialogButton.Primary,
                RequestedTheme = ThemeService.Instance.ElementTheme
            };

            var result = await DialogCoordinator.ShowAsync(dialog, ThemeService.Instance.ElementTheme);

            // F-04: só Restaurar e Descartar consomem os snapshots. Esc/cancel
            // ("Decidir depois") preserva tudo no disco para a próxima abertura.
            if (result is ContentDialogResult.Primary or ContentDialogResult.Secondary)
            {
                foreach (var (_, snapshot) in leftovers)
                {
                    var note = new Note();
                    note.RestoreFromSnapshot(snapshot);

                    if (result == ContentDialogResult.Primary)
                    {
                        // Reanexa o arquivo em background: nunca trava o fluxo de restauração
                        // mesmo se FutureAccessList.GetFileAsync travar (deadlock ou token expirado).
                        _ = ReattachSavedFileSafelyAsync(note, snapshot);
                    }
                    AddNoteTab(note);

                    if (!string.IsNullOrEmpty(snapshot.FilePath))
                    {
                        recoveredPaths.Add(snapshot.FilePath);
                    }
                }

                foreach (var (snapshotFile, _) in leftovers)
                {
                    try { await snapshotFile.DeleteAsync(); } catch { }
                }
            }

            return recoveredPaths;
        }

        /// <summary>Reanexa o arquivo salvo ao snapshot em background: nunca trava a restauração do texto.</summary>
        private async Task ReattachSavedFileSafelyAsync(Note note, RecoverySnapshot snapshot)
        {
            try
            {
                await note.TryReattachSavedFileAsync(snapshot);
            }
            catch
            {
                // Falha na reanexação: a nota fica com o texto do snapshot, sem arquivo vinculado.
            }
        }

        /// <summary>Reopens whatever real files were open last time — a plain convenience, unrelated to crash recovery.</summary>
        private async Task RestoreSessionAsync(HashSet<string> excludePaths)
        {
            var files = await SessionService.LoadAndClearAsync();

            foreach (var file in SessionRestorePolicy.Filter(files, file => file.Path, excludePaths))
            {
                var note = new Note();
                if (await note.OpenAsync(file))
                {
                    AddNoteTab(note);
                }
            }
        }

        private async Task RefreshSessionAsync()
        {
            var openFiles = NotesTabView.TabItems.OfType<TabViewItem>()
                .Select(t => t.Tag as Note)
                .Where(n => n?.File is not null)
                .Select(n => n!.File!);

            await SessionService.SaveOpenFilesAsync(openFiles);
        }

        private async Task RefreshRecentFilesMenuAsync()
        {
            var entries = await RecentFilesService.LoadAsync();

            RecentFilesMenuItem.Items.Clear();

            if (entries.Count == 0)
            {
                RecentFilesMenuItem.Items.Add(new MenuFlyoutItem { Text = "(nenhum arquivo recente)", IsEnabled = false });
                return;
            }

            foreach (var entry in entries)
            {
                var item = new MenuFlyoutItem { Text = entry.DisplayName };
                item.Click += async (s, e) => await OpenRecentFileAsync(entry);
                RecentFilesMenuItem.Items.Add(item);
            }
        }

        private async Task OpenRecentFileAsync(RecentFileEntry entry)
        {
            var file = await RecentFilesService.TryOpenAsync(entry);
            if (file is null)
            {
                await ShowInfoDialogAsync("Não foi possível abrir", $"\"{entry.DisplayName}\" não foi encontrado — pode ter sido movido ou excluído.");
                await RecentFilesService.RemoveAsync(entry);
                await RefreshRecentFilesMenuAsync();
                return;
            }

            if (FindTabByPath(file.Path) is TabViewItem existente)
            {
                NotesTabView.SelectedItem = existente;
                return;
            }

            var note = new Note();
            if (!await note.OpenAsync(file))
            {
                await ShowInfoDialogAsync("Não foi possível abrir o arquivo", note.LastError ?? "Erro desconhecido.");
                return;
            }

            AddNoteTab(note);
            await RefreshRecentFilesMenuAsync();
        }

        // ----- Tab management -----------------------------------------------------

        // Assinaturas de PropertyChanged por aba, guardadas para poderem ser
        // removidas no fechamento. Sem o -=, cada note fechado continuava
        // alcançável para sempre (leak medido em
        // docs/desempenho/PROFILING-MEMORIA-2026-12-11.md).
        private readonly Dictionary<Note, (PropertyChangedEventHandler Title, PropertyChangedEventHandler File)> noteHandlers = new();

        private void AddNoteTab(Note note, int? insertAtIndex = null)
        {
            var titleHandler = new PropertyChangedEventHandler((s, e) =>
            {
                if (e.PropertyName == nameof(Note.DisplayName)) { UpdateWindowTitle(); }
            });
            note.PropertyChanged += titleHandler;

            var page = new NotePage(note);
            page.RequestClose += async (s, e) =>
            {
                if (await ConfirmCloseNoteAsync(note))
                {
                    RemoveTab(note);
                }
            };

            var tabItem = new TabViewItem
            {
                Style = (Style)Application.Current.Resources["NoteTabItemStyle"],
                Header = note.DisplayName,
                Content = page,
                Tag = note,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                // Stable palette brushes (ThemeService mutates their Color on theme
                // change), so this one-time assignment covers every later swap.
                Background = ThemeService.Instance.Surface,
                Foreground = ThemeService.Instance.Foreground
            };

            var fileHandler = new PropertyChangedEventHandler((s, e) =>
            {
                if (e.PropertyName == nameof(Note.DisplayName))
                {
                    tabItem.Header = note.DisplayName;
                }
                if (e.PropertyName == nameof(Note.File))
                {
                    if (!startupRestorationInProgress)
                    {
                        _ = RefreshSessionAsync();
                    }
                    _ = RefreshRecentFilesMenuAsync();
                }
            });
            note.PropertyChanged += fileHandler;

            noteHandlers[note] = (titleHandler, fileHandler);

            if (insertAtIndex is int index && index >= 0 && index <= NotesTabView.TabItems.Count)
            {
                NotesTabView.TabItems.Insert(index, tabItem);
            }
            else
            {
                NotesTabView.TabItems.Add(tabItem);
            }

            NotesTabView.SelectedItem = tabItem;
            if (!startupRestorationInProgress)
            {
                _ = RefreshSessionAsync();
            }
        }

        /// <summary>
        /// Trocar de aba deve deixar o editor pronto para digitar sem um clique extra
        /// (mesmo comportamento de criar aba nova). O foco e adiado: durante o
        /// SelectionChanged o clique no cabecalho ainda pode tomar o foco de volta, e o
        /// conteudo da aba recem-selecionada pode ainda nao estar no visual tree.
        /// </summary>
        private void NotesTabView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateWindowTitle();
            DispatcherQueue.TryEnqueue(
                Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
                () => GetActiveNotePage()?.FocusEditorForTabActivation());
        }

        /// <summary>Removes a note's tab (if it has one) and clears its recovery snapshot — the one place all tab-closing paths should go through.</summary>
        private void RemoveTab(Note note)
        {
            var tabItem = NotesTabView.TabItems
                .OfType<TabViewItem>()
                .FirstOrDefault(t => ReferenceEquals(t.Tag, note));

            if (tabItem is not null)
            {
                // Soltar tudo que ancora a página ANTES de perder a referência:
                // o x:Bind mantém a página inscrita no ThemeService (singleton
                // vivo) e no noteModel; as assinaturas deste arquivo também saem.
                // Sem isso, cada aba fechada ficava enraizada para sempre
                // (~105–123 MB por ciclo de abrir/fechar de 10 MB;
                // docs/desempenho/PROFILING-MEMORIA-2026-12-11.md).
                if (tabItem.Content is NotePage page)
                {
                    page.ReleaseForClose();
                }

                if (noteHandlers.Remove(note, out var handlers))
                {
                    note.PropertyChanged -= handlers.Title;
                    note.PropertyChanged -= handlers.File;
                }

                NotesTabView.TabItems.Remove(tabItem);
            }

            note.StopAutosave();
            _ = note.ClearRecoveryAsync();
            _ = RefreshSessionAsync();

            // Devolver memória grande ao SO logo após o fechamento (sem o GC
            // explícito, a string UTF-16 de ~20 MB + a árvore nativa da página
            // só voltariam sob pressão de memória). Não-bloqueante.
            if (note.Text.Length > 5_000_000)
            {
                GC.Collect(2, GCCollectionMode.Optimized, blocking: false, compacting: false);
            }
        }

        private NotePage? GetActiveNotePage() => (NotesTabView.SelectedItem as TabViewItem)?.Content as NotePage;

        /// <summary>Caminho de documento recebido na ativação (associação de arquivos / "Abrir com"), aberto após o restore.</summary>
        public string? PendingLaunchPath { get; set; }

        /// <summary>
        /// Caminhos chegando enquanto o startup ainda restaura sessão/recovery (ativas
        /// redirecionadas por single-instancing): enfileirados até o restore terminar
        /// para não disputar com ele; depois, abertura imediata.
        /// </summary>
        private readonly List<string> pendingExternalOpens = new();

        public void EnqueueOpenPath(string path)
        {
            if (startupRestorationInProgress)
            {
                pendingExternalOpens.Add(path);
                return;
            }

            _ = OpenPathAsync(path);
        }

        /// <summary>
        /// Brings this window back to the foreground for an external activation (a
        /// document opened while the app was minimized). OverlappedPresenter.Restore
        /// alone is not enough on every Windows 10 build, and Window.Activate does not
        /// unminimize a window, so the Win32 restore/foreground pair is the fallback.
        /// IsIconic gates SW_RESTORE: calling it on a maximized window would unmaximize it.
        /// </summary>
        public void RestoreAndActivate()
        {
            if (AppWindow.Presenter is OverlappedPresenter presenter
                && presenter.State == OverlappedPresenterState.Minimized)
            {
                presenter.Restore();
            }

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            if (hwnd != IntPtr.Zero && IsIconic(hwnd))
            {
                ShowWindow(hwnd, SwRestore);
            }

            Activate();

            if (hwnd != IntPtr.Zero)
            {
                SetForegroundWindow(hwnd);
            }
        }

        private const int SwRestore = 9;

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        /// <summary>Atualiza o título da janela com o estado da aba ativa (nome + marcador de não salvo).</summary>
        private void UpdateWindowTitle()
        {
            var page = GetActiveNotePage();
            Title = page is null ? "Slinky Notes" : page.NoteDisplayName + " - Slinky Notes";
        }

        /// <summary>Abre um documento por caminho (ativação por arquivo / drag & drop), focando a aba se já estiver aberto.</summary>
        public async Task OpenPathAsync(string path)
        {
            try
            {
                if (FindTabByPath(path) is TabViewItem existente)
                {
                    NotesTabView.SelectedItem = existente;
                    return;
                }

                var pasta = await StorageFolder.GetFolderFromPathAsync(System.IO.Path.GetDirectoryName(path)!);
                var file = await pasta.GetFileAsync(System.IO.Path.GetFileName(path));
                var note = new Note();
                if (!await note.OpenAsync(file))
                {
                    await ShowInfoDialogAsync("Não foi possível abrir o arquivo", note.LastError ?? "Erro desconhecido.");
                    return;
                }
                AddNoteTab(note);
                await RefreshRecentFilesMenuAsync();
            }
            catch (Exception ex)
            {
                await ShowInfoDialogAsync("Não foi possível abrir o arquivo", ex.Message);
            }
        }

        private void RootGrid_DragOver(object sender, DragEventArgs e)
        {
            var deferral = e.GetDeferral();
            try
            {
                e.AcceptedOperation = e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems)
                    ? Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy
                    : Windows.ApplicationModel.DataTransfer.DataPackageOperation.None;
                e.Handled = true;
            }
            finally
            {
                deferral.Complete();
            }
        }

        private async void RootGrid_DragDrop(object sender, DragEventArgs e)
        {
            var deferral = e.GetDeferral();
            try
            {
                if (!e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
                {
                    return;
                }
                var items = await e.DataView.GetStorageItemsAsync();
                foreach (var file in items.OfType<StorageFile>())
                {
                    await OpenPathAsync(file.Path);
                }
            }
            finally
            {
                deferral.Complete();
            }
        }

        /// <summary>Finds the open tab backed by the given path, so re-opening a file focuses it instead of forking a second editable copy.</summary>
        private TabViewItem? FindTabByPath(string path)
            => NotesTabView.TabItems.OfType<TabViewItem>()
                .FirstOrDefault(t => t.Tag is Note n && n.File is not null
                    && string.Equals(n.File.Path, path, StringComparison.OrdinalIgnoreCase));

        private List<Note> GetOpenNotes() => NotesTabView.TabItems.OfType<TabViewItem>()
            .Select(t => t.Tag as Note)
            .Where(n => n is not null)
            .Cast<Note>()
            .ToList();

        private async Task<bool> ConfirmCloseNoteAsync(Note note)
        {
            if (!note.IsDirty)
            {
                return true;
            }

            if (DialogCoordinator.IsOpen)
            {
                return false;
            }

            var dialog = new ContentDialog
            {
                XamlRoot = this.Content.XamlRoot,
                Title = "Alterações não salvas",
                Content = $"Deseja salvar as alterações em \"{note.DisplayName.TrimEnd('•', ' ')}\" antes de continuar?",
                PrimaryButtonText = "Salvar",
                SecondaryButtonText = "Não salvar",
                CloseButtonText = "Cancelar",
                DefaultButton = ContentDialogButton.Primary,
                RequestedTheme = ThemeService.Instance.ElementTheme
            };

            var result = await DialogCoordinator.ShowAsync(dialog, ThemeService.Instance.ElementTheme);

            if (result is null or ContentDialogResult.None)
            {
                return false;
            }

            if (result == ContentDialogResult.Primary)
            {
                var saved = await note.SaveAsync();
                if (!saved && note.LastError is string error)
                {
                    await ShowInfoDialogAsync("Não foi possível salvar", error);
                }
                return saved;
            }

            return true;
        }

        private async void MainAppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            if (closeConfirmed)
            {
                return;
            }

            args.Cancel = true;
            if (closePromptOpen)
            {
                return;
            }

            closePromptOpen = true;
            try
            {
                await ConfirmAndExitAsync();
            }
            finally
            {
                closePromptOpen = false;
            }
        }

        private async Task ConfirmAndExitAsync()
        {
            var notes = GetOpenNotes();

            foreach (var note in notes)
            {
                if (!await ConfirmCloseNoteAsync(note))
                {
                    return;
                }
            }

            foreach (var note in notes)
            {
                await note.ClearRecoveryAsync();
            }

            closeConfirmed = true;
            Application.Current.Exit();
        }

        private void NotesTabView_AddTabButtonClick(TabView sender, object args) => AddNoteTab(new Note());

        private async void NotesTabView_TabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args)
        {
            var tabItem = args.Tab;

            if (tabItem.Tag is not Note note)
            {
                sender.TabItems.Remove(tabItem);
                return;
            }

            if (await ConfirmCloseNoteAsync(note))
            {
                RemoveTab(note);
            }
        }

        // ----- Menu: Arquivo --------------------------------------------------------

        private async void NovoMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (NotesTabView.SelectedItem is not TabViewItem currentTab || currentTab.Tag is not Note currentNote)
            {
                return;
            }

            if (!await ConfirmCloseNoteAsync(currentNote))
            {
                return;
            }

            int index = NotesTabView.TabItems.IndexOf(currentTab);
            RemoveTab(currentNote);
            AddNoteTab(new Note(), index);
        }

        private void NovaAbaMenuItem_Click(object sender, RoutedEventArgs e) => AddNoteTab(new Note());

        private async void NovaJanelaMenuItem_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var exePath = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exePath))
                {
                    await ShowInfoDialogAsync("Nova janela", "O caminho do aplicativo não está disponível.");
                    return;
                }

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "--new-window",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                await ShowInfoDialogAsync("Não foi possível abrir uma nova janela", ex.Message);
            }
        }

        private async void OpenFileButton_Click(object sender, RoutedEventArgs e)
        {
            var picker = new FileOpenPicker();
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            picker.FileTypeFilter.Add("*");

            var file = await picker.PickSingleFileAsync();
            if (file is null)
            {
                return;
            }

            if (FindTabByPath(file.Path) is TabViewItem existente)
            {
                NotesTabView.SelectedItem = existente;
                return;
            }

            var note = new Note();
            if (!await note.OpenAsync(file))
            {
                await ShowInfoDialogAsync("Não foi possível abrir o arquivo", note.LastError ?? "Erro desconhecido.");
                return;
            }
            AddNoteTab(note);
            await RefreshRecentFilesMenuAsync();
        }

        private async void SalvarMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (GetActiveNotePage() is NotePage page)
            {
                await page.SaveAsync();
                await RefreshRecentFilesMenuAsync();
            }
        }

        private async void SalvarComoMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (GetActiveNotePage() is NotePage page)
            {
                await page.SaveAsAsync();
                await RefreshRecentFilesMenuAsync();
            }
        }

        private async void ExcluirArquivoMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (GetActiveNotePage() is NotePage page)
            {
                await page.DeleteFileAsync();
            }
        }

        private void ConfigurarMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var themeWindow = new ThemeWindow();
            themeWindow.Activate();
        }

        private async void SairMenuItem_Click(object sender, RoutedEventArgs e)
        {
            await ConfirmAndExitAsync();
        }

        // ----- Menu: Editar ----------------------------------------------------------

        private void UndoMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.Undo();
        private void RedoMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.Redo();
        private void CutMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.Cut();
        private void CopyMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.Copy();
        private async void PasteMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var page = GetActiveNotePage();
            if (page is not null)
            {
                await page.Paste();
            }
        }
        private void DeleteSelectionMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.DeleteSelection();
        private void SelectAllMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.SelectAllText();
        private void ZoomInMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.ZoomIn();
        private void ZoomOutMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.ZoomOut();
        private void ZoomResetMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.ResetZoom();

        private void FindMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.OpenFindBar(withReplace: false);

        private void FindReplaceMenuItem_Click(object sender, RoutedEventArgs e) => GetActiveNotePage()?.OpenFindBar(withReplace: true);

        // ----- Atalhos de teclado -------------------------------------------------------
        // Only for actions with no native default handler. Ctrl+Z/X/C/V/A already work as
        // soon as NoteEditor has focus (TextBox handles those on its own) — adding a global
        // accelerator for them too would be redundant and risks fighting with that default
        // behavior, so they're intentionally left out here.

        private void NovoAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            NovoMenuItem_Click(this, new RoutedEventArgs());
        }

        private void NovaAbaAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            NovaAbaMenuItem_Click(this, new RoutedEventArgs());
        }

        private void AbrirAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            OpenFileButton_Click(this, new RoutedEventArgs());
        }

        private void SalvarAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            if (closePromptOpen || DialogCoordinator.IsOpen)
            {
                return;
            }
            SalvarMenuItem_Click(this, new RoutedEventArgs());
        }

        private void SalvarComoAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            if (closePromptOpen || DialogCoordinator.IsOpen)
            {
                return;
            }
            SalvarComoMenuItem_Click(this, new RoutedEventArgs());
        }

        private async void FecharAbaAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            if (closePromptOpen || DialogCoordinator.IsOpen || NotesTabView.SelectedItem is not TabViewItem { Tag: Note note })
            {
                return;
            }

            if (await ConfirmCloseNoteAsync(note))
            {
                RemoveTab(note);
                if (NotesTabView.TabItems.Count == 0)
                {
                    AddNoteTab(new Note());
                }
            }
        }

        private void FindAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            FindMenuItem_Click(this, new RoutedEventArgs());
        }

        private void FindReplaceAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            FindReplaceMenuItem_Click(this, new RoutedEventArgs());
        }

        private void ImprimirAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            ImprimirMenuItem_Click(this, new RoutedEventArgs());
        }

        private void ZoomInAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            ZoomInMenuItem_Click(this, new RoutedEventArgs());
        }

        private void ZoomOutAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            ZoomOutMenuItem_Click(this, new RoutedEventArgs());
        }

        private void ZoomResetAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            ZoomResetMenuItem_Click(this, new RoutedEventArgs());
        }

        // ----- Imprimir ---------------------------------------------------------------

        private void RegisterForPrinting()
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var printManager = PrintManagerInterop.GetForWindow(hwnd);
            printManager.PrintTaskRequested += PrintTask_Requested;

            printDocument = new PrintDocument();
            printDocumentSource = printDocument.DocumentSource;
            printDocument.Paginate += PrintDocument_Paginate;
            printDocument.GetPreviewPage += PrintDocument_GetPreviewPage;
            printDocument.AddPages += PrintDocument_AddPages;
        }

        private async void ImprimirMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var page = GetActiveNotePage();
            if (page is null)
            {
                return;
            }

            if (printDocument is null || !PrintManager.IsSupported())
            {
                await ShowInfoDialogAsync("Impressão", "A impressão não está disponível neste dispositivo.");
                return;
            }

            var settings = await ShowPrintSettingsDialogAsync();
            if (settings is null)
            {
                return; // Cancelar
            }

            currentPrintSettings = settings;
            printContentText = page.NoteText;
            printContentTitle = page.NoteTitle;

            try
            {
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                await PrintManagerInterop.ShowPrintUIForWindowAsync(hwnd);
            }
            catch
            {
                await ShowInfoDialogAsync("Impressão", "Não foi possível iniciar a impressão agora.");
            }
        }

        private async Task<PrintSettings?> ShowPrintSettingsDialogAsync()
        {
            var portraitRadio = new RadioButton { Content = "Retrato", GroupName = "Orientation", IsChecked = !currentPrintSettings.Landscape };
            var landscapeRadio = new RadioButton { Content = "Paisagem", GroupName = "Orientation", IsChecked = currentPrintSettings.Landscape };

            var orientationPanel = new StackPanel { Spacing = 4 };
            orientationPanel.Children.Add(new TextBlock { Text = "Orientação", Opacity = 0.7 });
            orientationPanel.Children.Add(portraitRadio);
            orientationPanel.Children.Add(landscapeRadio);

            var marginBox = new NumberBox
            {
                Header = "Margens (polegadas)",
                Value = currentPrintSettings.MarginInches,
                Minimum = 0,
                Maximum = 3,
                SmallChange = 0.25,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline
            };

            var scaleSlider = new Slider
            {
                Header = "Escala (%)",
                Minimum = 25,
                Maximum = 200,
                StepFrequency = 5,
                Value = currentPrintSettings.ScalePercent
            };

            var content = new StackPanel { Spacing = 16, Width = 320 };
            content.Children.Add(orientationPanel);
            content.Children.Add(marginBox);
            content.Children.Add(scaleSlider);

            var dialog = new ContentDialog
            {
                XamlRoot = this.Content.XamlRoot,
                Title = "Configurações de impressão",
                Content = content,
                PrimaryButtonText = "Imprimir",
                CloseButtonText = "Cancelar",
                DefaultButton = ContentDialogButton.Primary,
                RequestedTheme = ThemeService.Instance.ElementTheme
            };

            var result = await DialogCoordinator.ShowAsync(dialog, ThemeService.Instance.ElementTheme);
            if (result != ContentDialogResult.Primary)
            {
                return null;
            }

            return new PrintSettings
            {
                Landscape = landscapeRadio.IsChecked == true,
                MarginInches = double.IsNaN(marginBox.Value) ? currentPrintSettings.MarginInches : marginBox.Value,
                ScalePercent = double.IsNaN(scaleSlider.Value) ? currentPrintSettings.ScalePercent : scaleSlider.Value
            };
        }

        private void PrintTask_Requested(PrintManager sender, PrintTaskRequestedEventArgs args)
        {
            var printTask = args.Request.CreatePrintTask(
                string.IsNullOrEmpty(printContentTitle) ? "Slinky Notes" : printContentTitle,
                PrintTaskSourceRequested);

            printTask.Completed += PrintTask_Completed;
        }

        private void PrintTaskSourceRequested(PrintTaskSourceRequestedArgs args) => args.SetSource(printDocumentSource);

        private void PrintTask_Completed(PrintTask sender, PrintTaskCompletedEventArgs args)
        {
            if (args.Completion == PrintTaskCompletion.Failed)
            {
                DispatcherQueue.TryEnqueue(() => _ = ShowInfoDialogAsync("Impressão", "A impressão falhou."));
            }
        }

        private void PrintDocument_Paginate(object sender, PaginateEventArgs e)
        {
            printPreviewPages.Clear();

            var options = (PrintTaskOptions)e.PrintTaskOptions;
            options.Orientation = currentPrintSettings.Landscape ? PrintOrientation.Landscape : PrintOrientation.Portrait;
            var pageDescription = options.GetPageDescription(0);

            double pageWidth = pageDescription.PageSize.Width;
            double pageHeight = pageDescription.PageSize.Height;
            var pages = PrintPagination.Paginate(
                printContentText,
                pageWidth,
                pageHeight,
                currentPrintSettings.MarginInches,
                currentPrintSettings.ScalePercent);

            foreach (var page in pages)
            {
                var block = new TextBlock
                {
                    Text = string.Join("\n", page.Lines),
                    FontSize = page.FontSize,
                    FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
                    Width = page.ContentWidth,
                    Height = page.ContentHeight,
                    Foreground = new SolidColorBrush(Colors.Black),
                    TextWrapping = TextWrapping.NoWrap,
                    VerticalAlignment = VerticalAlignment.Top
                };

                var pageGrid = new Grid
                {
                    Width = pageWidth,
                    Height = pageHeight,
                    Background = new SolidColorBrush(Colors.White)
                };
                pageGrid.Padding = new Thickness(
                    Math.Max(0, currentPrintSettings.MarginInches) * 96.0);
                pageGrid.Children.Add(block);

                printPreviewPages.Add(pageGrid);
            }

            printDocument!.SetPreviewPageCount(printPreviewPages.Count, PreviewPageCountType.Intermediate);
        }

        private void PrintDocument_GetPreviewPage(object sender, GetPreviewPageEventArgs e)
        {
            printDocument!.SetPreviewPage(e.PageNumber, printPreviewPages[e.PageNumber - 1]);
        }

        private void PrintDocument_AddPages(object sender, AddPagesEventArgs e)
        {
            foreach (var page in printPreviewPages)
            {
                printDocument!.AddPage(page);
            }
            printDocument!.AddPagesComplete();
        }

        // ----- Small helpers -----------------------------------------------------------

        private async Task ShowInfoDialogAsync(string title, string message)
        {
            if (DialogCoordinator.IsOpen)
            {
                return;
            }
            var dialog = new ContentDialog
            {
                XamlRoot = this.Content.XamlRoot,
                Title = title,
                Content = message,
                CloseButtonText = "OK",
                RequestedTheme = ThemeService.Instance.ElementTheme
            };
            await DialogCoordinator.ShowAsync(dialog, ThemeService.Instance.ElementTheme);
        }
    }
}

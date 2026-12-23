using System;
using System.Threading.Tasks;
using SlinkyNotes.Models;
using SlinkyNotes.Views;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Xunit;

namespace SlinkyNotes.UITests
{
    [Trait("Category", "UI")]
    public class NotePageTests : IClassFixture<UITestFixture>
    {
        private readonly UITestFixture _fixture;

        public NotePageTests(UITestFixture fixture)
        {
            _fixture = fixture;
        }

        /// <summary>
        /// Converte um <see cref="IAsyncOperation{T}"/> do WinRT em <see cref="Task{T}"/>
        /// sem depender de <see cref="IAsyncOperation{T}.AsTask()"/> (nem sempre
        /// disponível em projetos de teste fora de um pacote MSIX).
        /// </summary>
        private static async Task<T> ToTask<T>(IAsyncOperation<T> operation)
        {
            var tcs = new TaskCompletionSource<T>();
            operation.Completed = (asyncInfo, status) =>
            {
                switch (status)
                {
                    case AsyncStatus.Completed:
                        tcs.TrySetResult(asyncInfo.GetResults());
                        break;
                    case AsyncStatus.Error:
                        tcs.TrySetException(new Exception("Operação assíncrona falhou."));
                        break;
                    case AsyncStatus.Canceled:
                        tcs.TrySetCanceled();
                        break;
                }
            };
            return await tcs.Task;
        }

        private static NotePage CreatePage(string initialText = "")
        {
            var note = new Note { Text = initialText };
            return new NotePage(note);
        }

        // ----- Zoom ---------------------------------------------------------------

        [Fact]
        public void ResetZoom_ReturnsFontSizeToDefault()
        {
            var page = CreatePage("linha um\nlinha dois");

            page.ZoomIn();   // 14 -> 16
            page.ZoomIn();   // 16 -> 18
            page.ResetZoom();

            Assert.Equal(14d, page.NoteEditor.FontSize);
        }

        [Fact]
        public void ZoomIn_IncreasesFontSizeByTwo()
        {
            var page = CreatePage("texto");

            page.ZoomIn();

            Assert.Equal(16d, page.NoteEditor.FontSize);
        }

        [Fact]
        public void ZoomOut_DecreasesFontSizeByTwo()
        {
            var page = CreatePage("texto");

            page.ZoomOut();

            Assert.Equal(12d, page.NoteEditor.FontSize);
        }

        [Fact]
        public void ZoomIn_ClampsAtMaxFontSize()
        {
            var page = CreatePage("texto");

            for (int i = 0; i < 20; i++)
            {
                page.ZoomIn();
            }

            Assert.Equal(40d, page.NoteEditor.FontSize);
        }

        [Fact]
        public void ZoomOut_ClampsAtMinFontSize()
        {
            var page = CreatePage("texto");

            for (int i = 0; i < 20; i++)
            {
                page.ZoomOut();
            }

            Assert.Equal(10d, page.NoteEditor.FontSize);
        }

        [Fact]
        public void NewPage_HasDefaultFontSizeOf14()
        {
            var page = CreatePage("qualquer texto");

            Assert.Equal(14d, page.NoteEditor.FontSize);
        }

        // ----- Barra de status (Ln/Col) -------------------------------------------

        [Fact]
        public void StatusBar_UpdatesLineAndColumnWhenCaretMovesWithoutTextChange()
        {
            var page = CreatePage("linha um\nlinha dois");

            // Move o caret como um clique de mouse: sem mudanca de texto e sem
            // mudanca de foco. Antes do SelectionChanged, Ln/Col ficava parado.
            page.NoteEditor.Select(9, 0); // inicio da segunda linha

            Assert.Contains("Ln 2, Col 1", page.EditorStatusText);
        }

        [Fact]
        public void StatusBar_UpdatesBackWhenCaretReturnsToFirstLine()
        {
            var page = CreatePage("linha um\nlinha dois");
            page.NoteEditor.Select(9, 0);

            page.NoteEditor.Select(2, 0);

            Assert.Contains("Ln 1, Col 3", page.EditorStatusText);
        }

        // ----- Colagem (Paste) ----------------------------------------------------

        [Fact]
        public async Task Paste_InsertsClipboardTextAtEditorFontSize()
        {
            var page = CreatePage("texto existente");
            page.ResetZoom();

            var package = new DataPackage();
            package.SetText(" texto colado");
            Clipboard.SetContent(package);

            page.Paste();

            await Task.Delay(100);

            Assert.Equal("texto existente texto colado", page.NoteEditor.Text);
            Assert.Equal(14d, page.NoteEditor.FontSize);
        }

        [Fact]
        public async Task Paste_AdoptsZoomedFontSize()
        {
            var page = CreatePage("texto existente");
            page.ZoomIn(); // FontSize 16

            var package = new DataPackage();
            package.SetText(" colado");
            Clipboard.SetContent(package);

            page.Paste();
            await Task.Delay(100);

            Assert.Equal("texto existente colado", page.NoteEditor.Text);
            Assert.Equal(16d, page.NoteEditor.FontSize);
        }

        [Fact]
        public async Task Paste_DoesNothingWhenClipboardHasNoText()
        {
            var page = CreatePage("texto existente");

            Clipboard.SetContent(new DataPackage());

            page.Paste();
            await Task.Delay(100);

            Assert.Equal("texto existente", page.NoteEditor.Text);
        }

        [Fact]
        public async Task Paste_ReplacesSelection()
        {
            var page = CreatePage("início meio fim");
            page.NoteEditor.Select(7, 5); // seleciona "meio"

            var package = new DataPackage();
            package.SetText("TERMO");
            Clipboard.SetContent(package);

            page.Paste();
            await Task.Delay(100);

            Assert.Equal("início TERMO fim", page.NoteEditor.Text);
        }

        // ----- Copiar (Copy) ------------------------------------------------------

        [Fact]
        public async Task Copy_PlacesSelectedTextOnClipboard()
        {
            var page = CreatePage("texto para copiar");
            page.NoteEditor.Select(6, 5); // seleciona "para"

            page.Copy();

            var content = Clipboard.GetContent();
            Assert.True(content.Contains(StandardDataFormats.Text));
            var text = await ToTask(content.GetTextAsync());
            Assert.Equal("para", text);
        }

        [Fact]
        public async Task Copy_DoesNothingWhenNothingSelected()
        {
            var page = CreatePage("texto");

            page.Copy();

            var content = Clipboard.GetContent();
            Assert.False(content.Contains(StandardDataFormats.Text));
        }

        // ----- Recortar (Cut) -----------------------------------------------------

        [Fact]
        public async Task Cut_PlacesSelectedTextOnClipboardAndRemovesFromEditor()
        {
            var page = CreatePage("início meio fim");
            page.NoteEditor.Select(7, 5); // seleciona "meio"

            page.Cut();

            var content = Clipboard.GetContent();
            Assert.True(content.Contains(StandardDataFormats.Text));
            Assert.Equal("meio", await ToTask(content.GetTextAsync()));

            Assert.Equal("início  fim", page.NoteEditor.Text);
        }

        [Fact]
        public async Task Cut_DoesNothingWhenNothingSelected()
        {
            var page = CreatePage("texto");

            page.Cut();

            Assert.Equal("texto", page.NoteEditor.Text);
        }

        // ----- Delete / SelectAll -------------------------------------------------

        [Fact]
        public void DeleteSelection_ClearsSelectedText()
        {
            var page = CreatePage("início meio fim");
            page.NoteEditor.Select(7, 5); // seleciona "meio"

            page.DeleteSelection();

            Assert.Equal("início  fim", page.NoteEditor.Text);
        }

        [Fact]
        public void SelectAllText_SelectsEntireDocument()
        {
            var page = CreatePage("abc");

            page.SelectAllText();

            Assert.Equal(3, page.NoteEditor.SelectionLength);
            Assert.Equal("abc", page.NoteEditor.SelectedText);
        }

        // ----- Undo / Redo --------------------------------------------------------

        [Fact]
        public void Undo_CanUndoAfterEdit()
        {
            var page = CreatePage("texto");

            page.NoteEditor.SelectedText = " alterado";

            Assert.True(page.NoteEditor.CanUndo);
            page.Undo();
            Assert.Equal("texto", page.NoteEditor.Text);
        }

        [Fact]
        public void Redo_CanRedoAfterUndo()
        {
            var page = CreatePage("texto");

            page.NoteEditor.SelectedText = " alterado";
            page.Undo();

            Assert.True(page.NoteEditor.CanRedo);
            page.Redo();
            Assert.Equal("texto alterado", page.NoteEditor.Text);
        }
    }
}

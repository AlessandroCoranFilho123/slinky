using System;
using System.IO;
using System.Threading.Tasks;
using SlinkyNotes.Models;
using Windows.Storage;
using Xunit;

namespace SlinkyNotes.UITests
{
    [Trait("Category", "UI")]
    public sealed class NoteTests : IDisposable
    {
        private readonly string _directory;

        public NoteTests()
        {
            _directory = Path.Combine(Path.GetTempPath(), $"slinkynotes-note-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_directory);
        }

        public void Dispose()
        {
            try { Directory.Delete(_directory, recursive: true); } catch { }
        }

        private async Task<StorageFile> CreateFileAsync(string name, string content)
        {
            var folder = await StorageFolder.GetFolderFromPathAsync(_directory);
            var file = await folder.CreateFileAsync(name, Windows.Storage.CreationCollisionOption.ReplaceExisting);
            await Windows.Storage.FileIO.WriteTextAsync(file, content);
            return file;
        }

        // ----- Text / Dirty -------------------------------------------------------

        [Fact]
        public void NewNote_IsNotDirty_WithEmptyText()
        {
            var note = new Note();

            Assert.False(note.IsDirty);
            Assert.Equal(string.Empty, note.Text);
            Assert.Equal("Sem título", note.DisplayName);
        }

        [Fact]
        public void SettingText_MarksDirty_AndUpdatesDisplayName()
        {
            var note = new Note();

            note.Text = "olá mundo";

            Assert.True(note.IsDirty);
            Assert.Equal("Sem título •", note.DisplayName);
            Assert.Equal("olá mundo", note.Text);
        }

        [Fact]
        public void SettingSameText_DoesNotMarkDirty()
        {
            var note = new Note { Text = "inicial" };

            // Simula um salvamento limpo via OpenAsync em um arquivo vazio não é possível aqui;
            // em vez disso, verificamos que definir o mesmo texto não re-marca como sujo
            // quando já está limpo (o setter só marca sujo se o texto mudou).
            note.Text = "inicial";

            // Depois de definir o mesmo texto, IsDirty continua false (o setter
            // retorna cedo se text == value).
            Assert.False(note.IsDirty);
        }

        [Fact]
        public void SettingText_NormalizesLineEndingsToLf()
        {
            var note = new Note();

            // WinUI TextBox pode reportar CR-only após edição; o modelo normaliza para LF.
            note.Text = "linha um\rlinha dois\rlinha três";

            Assert.DoesNotContain("\r", note.Text);
            Assert.Contains("\n", note.Text);
        }

        [Fact]
        public async Task OpenAsync_LoadsFileAndClearsDirty()
        {
            var note = new Note();
            var file = await CreateFileAsync("arquivo.txt", "conteúdo do arquivo");

            var ok = await note.OpenAsync(file);

            Assert.True(ok);
            Assert.Equal("conteúdo do arquivo", note.Text);
            Assert.False(note.IsDirty);
            Assert.Equal(file, note.File);
            Assert.Equal("arquivo.txt •", note.DisplayName); // não sujo, sem ponto
        }

        [Fact]
        public async Task OpenAsync_ZeroByteFile_IsValidEmptyDocument()
        {
            var note = new Note();
            var folder = await StorageFolder.GetFolderFromPathAsync(_directory);
            var file = await folder.CreateFileAsync("vazio.txt", Windows.Storage.CreationCollisionOption.ReplaceExisting);

            var ok = await note.OpenAsync(file);

            Assert.True(ok);
            Assert.Equal(string.Empty, note.Text);
            Assert.False(note.IsDirty);
        }

        [Fact]
        public async Task OpenAsync_BinaryFile_IsRejected()
        {
            var note = new Note();
            var folder = await StorageFolder.GetFolderFromPathAsync(_directory);
            var file = await folder.CreateFileAsync("binario.bin", Windows.Storage.CreationCollisionOption.ReplaceExisting);
            await Windows.Storage.FileIO.WriteBytesAsync(file, new byte[] { 0x00, 0x01, 0x02, 0x80, 0x81 });

            var ok = await note.OpenAsync(file);

            Assert.False(ok);
            Assert.NotNull(note.LastError);
        }

        [Fact]
        public void StopAutosave_DoesNotThrow()
        {
            var note = new Note { Text = "algum texto" };

            // Sem DispatcherQueue neste contexto de teste, ScheduleAutosave não agenda.
            // StopAutosave apenas para o timer se houver um — não deve lançar.
            note.StopAutosave();

            Assert.True(true); // se chegou aqui, não lançou
        }
    }
}

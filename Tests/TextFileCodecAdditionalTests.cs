using System.Text;
using Xunit;

namespace SlinkyNotes.Tests
{
    /// <summary>
    /// Casos adicionais de fallback Windows-1252 para bytes que não são UTF-8 valido.
    /// O decodificador nunca deve lancar excecao nesses casos: deve cair em Windows-1252
    /// (decoder com replacement fallback) e retornar texto valido.
    /// </summary>
    public sealed class TextFileCodecAdditionalTests
    {
        [Theory]
        [InlineData(new byte[] { 0x80 })]                       // euro sign
        [InlineData(new byte[] { 0xA3 })]                       // pound sign
        [InlineData(new byte[] { 0xE7 })]                       // c cedilla
        [InlineData(new byte[] { 0xC3, 0x20 })]                 // incomplete UTF-8 sequence then space
        [InlineData(new byte[] { 0xF5, 0x80, 0x80, 0x80 })]     // invalid UTF-8 lead byte (> 0xF4)
        [InlineData(new byte[] { 0x20, 0x80, 0x20 })]           // continuation byte without lead
        public void Decode_InvalidUtf8Bytes_FallBackToWindows1252(byte[] bytes)
        {
            // Nenhum desses arrays e UTF-8 valido, portanto o decodificador cai no
            // Windows-1252 e nunca lancar excecao (replacement fallback no decoder).
            var result = TextFileCodec.Decode(bytes);

            Assert.NotNull(result.Text);
            Assert.Equal(TextEncodingKind.Windows1252, result.Encoding);
            Assert.False(result.HasBom);
        }
    }
}

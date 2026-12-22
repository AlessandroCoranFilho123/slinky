using System.Text;
using SlinkyNotes;
using SlinkyNotes.Services;
using Xunit;

namespace SlinkyNotes.Tests;

/// <summary>
/// Fuzzing determinístico (semente fixa) contra os contratos de entrada não
/// confiável: bytes de arquivo, JSON de sessão/recovery/fila e busca. As
/// entradas são geradas com RNG semeado, então qualquer falha reproduz
/// exatamente. Exceções fora do contrato documentado quebram o build.
/// </summary>
public sealed class FuzzTests
{
    private const int Seed = 20261211;

    private static Random Rng(int offset) => new(Seed + offset);

    private static byte[] RandomBytes(Random rng, int length)
    {
        var bytes = new byte[length];
        rng.NextBytes(bytes);
        return bytes;
    }

    private static string RandomGarbage(Random rng, int chars)
    {
        var builder = new StringBuilder(chars);
        for (var i = 0; i < chars; i++)
        {
            builder.Append((char)rng.Next(1, 0xD7FF));
        }
        return builder.ToString();
    }

    // ---- TextFileCodec -----------------------------------------------------

    [Fact]
    public void Decode_NeverThrowsOnArbitraryBytes()
    {
        var rng = Rng(1);
        var payloads = new List<byte[]>();

        // lixo aleatório em vários tamanhos
        for (var i = 0; i < 300; i++)
        {
            payloads.Add(RandomBytes(rng, rng.Next(0, 4096)));
        }

        // truncamentos em todas as posições de payloads válidos nas 4 codificações
        var valid = new[]
        {
            Encoding.UTF8.GetBytes("texto com acentos ação\r\nlinha 2\n"),
            Encoding.Unicode.GetBytes("texto utf16 le\r\n"),
            Encoding.BigEndianUnicode.GetBytes("texto utf16 be\n"),
            Encoding.GetEncoding(1252).GetBytes("windows-1252 çãõ\r\n")
        };
        foreach (var payload in valid)
        {
            for (var cut = 0; cut <= payload.Length; cut++)
            {
                payloads.Add(payload.Take(cut).ToArray());
            }
        }

        // mutações de bit em payload válido
        for (var i = 0; i < 200; i++)
        {
            var copy = (byte[])valid[rng.Next(valid.Length)].Clone();
            copy[rng.Next(copy.Length)] ^= (byte)(1 << rng.Next(8));
            payloads.Add(copy);
        }

        foreach (var bytes in payloads)
        {
            var result = TextFileCodec.Decode(bytes);
            Assert.NotNull(result.Text);
            Assert.True(result.Text.Length <= bytes.Length + 1, "decode nunca expande além de ~1 char por byte");
        }
    }

    [Fact]
    public void Roundtrip_IsStableForValidTextInEveryEncoding()
    {
        var rng = Rng(2);
        // tokens de code point inteiro: nunca gera surrogate não pareado
        // (texto com surrogate órfão não é texto válido e o .NET o substitui
        // por U+FFFD na codificação — comportamento da plataforma, não do app).
        var tokens = new[] { "a", "b", "c", " ", "x", "ç", "ã", "é", "ê", "À", "\r\n", "\n", "\t", "漢", "字", "😀", "0", "1", "." };
        for (var i = 0; i < 120; i++)
        {
            var builder = new StringBuilder();
            var length = rng.Next(0, 600);
            for (var c = 0; c < length; c++)
            {
                builder.Append(tokens[rng.Next(tokens.Length)]);
            }
            var text = builder.ToString();

            foreach (var kind in new[] { TextEncodingKind.Utf8, TextEncodingKind.Utf16LittleEndian, TextEncodingKind.Utf16BigEndian })
            {
                // UTF-16 só é detectável COM BOM (Note.cs:126 rejeita o resto como
                // binário antes de decodificar) — é o caso que o app produz.
                var hasBom = kind == TextEncodingKind.Utf8 ? rng.Next(2) == 0 : true;
                var bytes = TextFileCodec.Encode(text, kind, hasBom);
                var decoded = TextFileCodec.Decode(bytes);
                // o texto normalizado (LF) é o invariante do editor
                var normalized = TextFileCodec.NormalizeLineEndings(text, out _);
                Assert.Equal(normalized, decoded.Text);
            }
        }
    }

    [Fact]
    public void Encode_Windows1252_ThrowsDocumentedExceptionForUnmappableChar()
    {
        // contrato de QA-2026-10-30: 1252 usa ExceptionFallback na codificação —
        // caracteres fora da tabela estouram (o chamador reporta LastError).
        Assert.Throws<EncoderFallbackException>(() => TextFileCodec.Encode("漢字", TextEncodingKind.Windows1252));
    }

    [Fact]
    public void Utf16WithoutBom_IsDetectedAsBinary_NotSilentlyDecoded()
    {
        // rede de segurança da abertura (Note.cs:126): UTF-16 sem BOM é
        // indetectável como texto (cheio de NULs) e precisa ser rejeitado como
        // binário — nunca decodificado como Windows-1252 e salvo corrompido.
        var bytes = TextFileCodec.Encode("texto com acentos çã\r\n", TextEncodingKind.Utf16LittleEndian, hasBom: false);

        Assert.True(TextFileCodec.LooksLikeBinary(bytes));
    }

    // ---- SessionStateCodec -------------------------------------------------

    public static IEnumerable<object[]> MalformedJson()
    {
        var rng = Rng(3);
        var valid = SessionStateCodec.Serialize(new[] { "token-a", "token-b" });
        var list = new List<object[]>
        {
            new object[] { null! },
            new object[] { string.Empty },
            new object[] { "   " },
            new object[] { "null" },
            new object[] { "5" },
            new object[] { "{}" },
            new object[] { "[" },
            new object[] { "]" },
            new object[] { "[,]" },
            new object[] { "[\"a\"," },
            new object[] { "[" + new string('[', 5000) + new string(']', 5000) + "]" },
            new object[] { "[" + string.Join(",", Enumerable.Repeat("\"\u00e9\"", 5000)) + "]" },
            new object[] { RandomGarbage(rng, 300) },
        };
        for (var cut = 1; cut < valid.Length; cut++)
        {
            list.Add(new object[] { valid[..cut] });
        }
        for (var i = 0; i < 60; i++)
        {
            var builder = new StringBuilder("[");
            var items = rng.Next(0, 8);
            for (var t = 0; t < items; t++)
            {
                if (t > 0) builder.Append(',');
                builder.Append(rng.Next(3) switch
                {
                    0 => "\"token\"",
                    1 => rng.Next(2).ToString(),
                    _ => RandomGarbage(rng, rng.Next(1, 12)),
                });
            }
            builder.Append(rng.Next(2) == 0 ? "]" : "");
            list.Add(new object[] { builder.ToString() });
        }
        return list;
    }

    [Theory]
    [MemberData(nameof(MalformedJson))]
    public void SessionStateCodec_TryDeserialize_NeverThrows(string? json)
    {
        var ok = SessionStateCodec.TryDeserialize(json, out var tokens);

        Assert.NotNull(tokens);
        if (ok)
        {
            Assert.All(tokens, t => Assert.False(string.IsNullOrWhiteSpace(t)));
            Assert.Equal(tokens.Count, tokens.Distinct(StringComparer.Ordinal).Count());
        }
        else
        {
            Assert.Empty(tokens);
        }
    }

    [Theory]
    [MemberData(nameof(MalformedJson))]
    public void RecoverySnapshotCodec_TryDeserialize_NeverThrows(string? json)
    {
        var ok = RecoverySnapshotCodec.TryDeserialize(json, out var snapshot);

        if (ok)
        {
            Assert.NotNull(snapshot);
            Assert.NotNull(snapshot!.Text);
        }
        else
        {
            Assert.Null(snapshot);
        }
    }

    [Fact]
    public void RecoverySnapshotCodec_Roundtrip_PreservesFields()
    {
        var snapshot = new RecoverySnapshot
        {
            OwnerProcessId = 1234,
            Text = "linha 1\r\nlinha 2 — acentos çã\u00e9 漢字😀",
            FilePath = "C:\\temp\\arquivo.txt",
            FileToken = "{GUID}",
            SavedAt = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Local),
            Encoding = TextEncodingKind.Windows1252,
            HasBom = true,
            LineEnding = LineEndingKind.Mixed
        };

        var ok = RecoverySnapshotCodec.TryDeserialize(RecoverySnapshotCodec.Serialize(snapshot), out var restored);

        Assert.True(ok);
        Assert.Equal(snapshot.Text, restored!.Text);
        Assert.Equal(snapshot.FilePath, restored.FilePath);
        Assert.Equal(snapshot.OwnerProcessId, restored.OwnerProcessId);
        Assert.Equal(snapshot.Encoding, restored.Encoding);
        Assert.Equal(snapshot.LineEnding, restored.LineEnding);
        Assert.Equal(snapshot.HasBom, restored.HasBom);
    }

    // ---- ExternalOpenQueuePolicy -------------------------------------------

    [Theory]
    [MemberData(nameof(MalformedJson))]
    public void ExternalOpenQueuePolicy_TakeAllAndMerge_NeverThrow(string? json)
    {
        var taken = ExternalOpenQueuePolicy.TakeAll(json);
        Assert.NotNull(taken);

        var merged = ExternalOpenQueuePolicy.Merge(json, "C:\\novo\\caminho.txt");
        var re = ExternalOpenQueuePolicy.TakeAll(merged);
        Assert.Contains("C:\\novo\\caminho.txt", re);
    }

    // ---- TextSearch ----------------------------------------------------------

    [Fact]
    public void TextSearch_Fuzz_ReplaceAllAgreesWithCountAndFindAll()
    {
        var rng = Rng(4);
        var alphabet = "aAbB \t\r\nçÇé漢字😀xX.";
        for (var iteration = 0; iteration < 300; iteration++)
        {
            var builder = new StringBuilder();
            var length = rng.Next(0, 400);
            for (var c = 0; c < length; c++)
            {
                builder.Append(alphabet[rng.Next(alphabet.Length)]);
            }
            var text = builder.ToString();

            var termBuilder = new StringBuilder();
            var termLength = rng.Next(1, 6);
            for (var c = 0; c < termLength; c++)
            {
                termBuilder.Append(alphabet[rng.Next(alphabet.Length)]);
            }
            var term = termBuilder.ToString();
            var comparison = rng.Next(2) == 0 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var replacement = RandomGarbage(rng, rng.Next(0, 5));

            var found = TextSearch.FindAll(text, term, comparison);
            var counted = TextSearch.CountOccurrences(text, term, comparison);
            var (replaced, replaceCount) = TextSearch.ReplaceAll(text, term, replacement, comparison);

            Assert.Equal(counted, found.Count);
            Assert.Equal(counted, replaceCount);
            if (counted == 0)
            {
                Assert.Equal(text, replaced);
            }

            var from = rng.Next(-2, text.Length + 2);
            var next = TextSearch.FindNextIndex(text, term, from, forward: true, comparison);
            Assert.True(next == -1 || (next >= 0 && next <= text.Length - term.Length));
        }
    }
}

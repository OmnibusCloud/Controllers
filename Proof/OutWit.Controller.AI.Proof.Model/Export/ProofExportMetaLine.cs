using System.Text;
using System.Text.Json;
using System.Text.Unicode;

namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// Reads the first line of an export, which must be the meta object as the exporter writes it:
/// <c>{"meta":{"exporter":{"name":"...","version":"..."},"format":{"version":"..."},"lean":{"githash":"...","version":"..."}}}</c>,
/// these keys in this order and no other, each value a plain string of 1 to 64 printable ASCII
/// characters. The exporter must be <c>lean4export</c>, the format of the line 3.1, and the Lean
/// version and git hash the ones the caller expects, when it expects any. Whatever is wrong
/// with the line is the one refusal <see cref="ProofExportCodes.META_INVALID"/>, but for a blank
/// outside a string, which is <see cref="ProofExportCodes.JSON_INVALID"/> on this line as on
/// every other (<see cref="ProofExportBlanks"/>).
/// </summary>
internal static class ProofExportMetaLine
{
    #region Constants

    private const string EXPORTER = "lean4export";
    private const string FORMAT_LINE = "3.1.";

    private const byte FIRST_PRINTABLE = 0x21;
    private const byte LAST_PRINTABLE = 0x7E;

    #endregion

    #region Functions

    /// <summary>
    /// Reads the line.
    /// </summary>
    /// <param name="line">The first line of the export, without its line break.</param>
    /// <param name="expectations">What the caller expects of it.</param>
    /// <param name="maxJsonDepth">The deepest nesting of objects and arrays in a line.</param>
    /// <returns>What the line says, and whether it is the meta line asked for.</returns>
    public static ProofExportMetaData Read(ReadOnlySpan<byte> line, ProofExportExpectations expectations, int maxJsonDepth)
    {
        var meta = new ProofExportMetaData();
        var refusal = new ProofExportRefusal();

        if (!Utf8.IsValid(line))
        {
            refusal.Set(ProofExportCodes.JSON_INVALID, "it is not UTF-8");
        }
        else if (ProofExportBlanks.Outside(line))
        {
            meta.Verdict = ProofExportCodes.JSON_INVALID;
            meta.Reason = ProofExportBlanks.REASON;
            return meta;
        }
        else
        {
            try
            {
                var cursor = new ProofExportCursor(line, maxJsonDepth, refusal);
                if (Fields(ref cursor, meta))
                    Hold(meta, expectations, refusal);
            }
            catch (JsonException)
            {
                refusal.Set(ProofExportCodes.JSON_INVALID, "it is not one JSON value");
            }
        }

        if (refusal.Code == null)
        {
            meta.Verdict = ProofExportCodes.ACCEPTED;
            return meta;
        }

        meta.Verdict = ProofExportCodes.META_INVALID;
        meta.Reason = $"the first line is not the meta line asked for: {refusal.Reason}";
        return meta;
    }

    private static bool Fields(ref ProofExportCursor cursor, ProofExportMetaData meta)
    {
        if (!(cursor.Object() && cursor.Key("meta"u8) && cursor.Object()
              && cursor.Key("exporter"u8) && cursor.Object()
              && cursor.Key("name"u8) && Value(ref cursor, out var exporter)
              && cursor.Key("version"u8) && Value(ref cursor, out var exporterVersion) && cursor.End()
              && cursor.Key("format"u8) && cursor.Object()
              && cursor.Key("version"u8) && Value(ref cursor, out var format) && cursor.End()
              && cursor.Key("lean"u8) && cursor.Object()
              && cursor.Key("githash"u8) && Value(ref cursor, out var githash)
              && cursor.Key("version"u8) && Value(ref cursor, out var lean) && cursor.End()
              && cursor.End() && cursor.End() && cursor.Finish()))
            return false;

        meta.Exporter = exporter;
        meta.ExporterVersion = exporterVersion;
        meta.Format = format;
        meta.Lean = lean;
        meta.LeanGithash = githash;
        return true;
    }

    /// <summary>Reads one value of the meta object: short, plain and printable, so that it can be shown and stored as it is.</summary>
    private static bool Value(ref ProofExportCursor cursor, out string value)
    {
        value = "";
        if (!cursor.Word())
            return false;

        var bytes = cursor.Value;
        if (bytes.IsEmpty || bytes.Length > ProofExportLimits.META_CHARACTERS || bytes.IndexOfAnyExceptInRange(FIRST_PRINTABLE, LAST_PRINTABLE) >= 0)
            return cursor.Refuse($"a value of it is not 1 to {ProofExportLimits.META_CHARACTERS} printable ASCII characters");

        value = Encoding.ASCII.GetString(bytes);
        return true;
    }

    private static bool Hold(ProofExportMetaData meta, ProofExportExpectations expectations, ProofExportRefusal refusal)
    {
        if (meta.Exporter != EXPORTER)
            return refusal.Set(ProofExportCodes.META_INVALID, $"the exporter is '{meta.Exporter}', not {EXPORTER}");

        if (!IsFormat(meta.Format))
            return refusal.Set(ProofExportCodes.META_INVALID, $"the format is '{meta.Format}', not of the line 3.1");

        if (expectations.Lean != null && meta.Lean != expectations.Lean)
            return refusal.Set(ProofExportCodes.META_INVALID, $"the Lean version is '{meta.Lean}', expected '{ProofExportText.Token(expectations.Lean)}'");

        if (expectations.LeanGithash != null && meta.LeanGithash != expectations.LeanGithash)
            return refusal.Set(ProofExportCodes.META_INVALID, $"the Lean git hash is '{meta.LeanGithash}', expected '{ProofExportText.Token(expectations.LeanGithash)}'");

        return true;
    }

    /// <summary>Whether a format version is of the line 3.1: <c>3.1.</c> and a patch number in digits.</summary>
    private static bool IsFormat(string format)
    {
        if (!format.StartsWith(FORMAT_LINE, StringComparison.Ordinal) || format.Length == FORMAT_LINE.Length)
            return false;

        for (var index = FORMAT_LINE.Length; index < format.Length; index++)
        {
            if (!char.IsAsciiDigit(format[index]))
                return false;
        }

        return true;
    }

    #endregion
}

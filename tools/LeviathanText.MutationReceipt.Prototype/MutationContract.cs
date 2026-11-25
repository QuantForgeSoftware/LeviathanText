using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Text.RegularExpressions;

namespace LeviathanText.MutationReceipt.Prototype;

public sealed class ReceiptContractException(string code) : Exception("The bounded prototype contract refused this input.")
{
    public string Code { get; } = code;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExpectedOwnerV1
{
    public required string WorkspaceNamespace { get; init; }
    public required string AccountId { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AppendOperationV1
{
    public required int FormatVersion { get; init; }
    public required ExpectedOwnerV1 ExpectedOwner { get; init; }
    public required string OperationId { get; init; }
    public required string ProjectId { get; init; }
    public required string LineId { get; init; }
    public required string Layer { get; init; }
    public required string Text { get; init; }
    public required string? RequestedParentRevisionId { get; init; }
    public required bool Merge { get; init; }
}

public sealed record LookupOperationV1(ExpectedOwnerV1 ExpectedOwner, string OperationId,
    string ProjectId, string LineId, string Layer, string RequestFingerprint);

// Mode/current credential generation are trusted server-admission model inputs, not an API authentication implementation.
public sealed record AdmittedActor(string Mode, string AccountId, long CredentialGeneration);
public sealed record ContinuityAdmission(string WorkspaceNamespace, bool Verified);

public static partial class MutationFingerprint
{
    public const int MaximumTextBytes = 65_536, MaximumTextScalars = 32_768, MaximumEncodingBytes = 70_000;
    public const int MaximumWireBytes = 262_144;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public static AppendOperationV1 Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MaximumWireBytes) throw new ReceiptContractException("InvalidRequest");
        try
        {
            StrictUtf8.GetString(bytes); // Reject invalid wire UTF8 rather than repairing it.
            RejectDuplicateProperties(bytes);
            var request = JsonSerializer.Deserialize<AppendOperationV1>(bytes, Json)
                ?? throw new ReceiptContractException("InvalidRequest");
            Validate(request);
            return request;
        }
        catch (ReceiptContractException) { throw; }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException)
        { throw new ReceiptContractException("InvalidRequest"); }
    }

    private static void RejectDuplicateProperties(ReadOnlySpan<byte> bytes)
    {
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { MaxDepth = 16 });
        var objects = new Stack<HashSet<string>>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.StartObject) objects.Push(new(StringComparer.Ordinal));
            else if (reader.TokenType == JsonTokenType.EndObject) objects.Pop();
            else if (reader.TokenType == JsonTokenType.PropertyName
                && !objects.Peek().Add(reader.GetString()!)) throw new ReceiptContractException("InvalidRequest");
        }
    }

    public static void ValidateOwner(ExpectedOwnerV1? owner)
    {
        if (owner is null || !CanonicalUuid(owner.WorkspaceNamespace) || owner.AccountId is null
            || !AccountPattern().IsMatch(owner.AccountId)
            || owner.AccountId is "usr-local" or "usr-bootstrap") throw new ReceiptContractException("InvalidOwner");
    }

    public static void Validate(AppendOperationV1? request)
    {
        if (request is null || request.FormatVersion != 1) throw new ReceiptContractException("InvalidRequest");
        ValidateOwner(request.ExpectedOwner);
        if (!CanonicalUuid(request.OperationId) || !Entity(request.ProjectId, "col") || !Entity(request.LineId, "ln")
            || request.Layer is not ("L1Diplomatic" or "L2Editorial")
            || request.RequestedParentRevisionId is not null && !Entity(request.RequestedParentRevisionId, "rev"))
            throw new ReceiptContractException("InvalidRequest");
        TextBytes(request.Text);
    }

    public static bool CanonicalUuid(string? value) => value is { Length: 36 }
        && Guid.TryParseExact(value, "D", out var parsed) && parsed != Guid.Empty
        && parsed.ToString("D") == value;

    public static bool Entity(string? value, string prefix) => value is not null
        && value.StartsWith(prefix + "-", StringComparison.Ordinal)
        && value.Length > prefix.Length + 1 && value.Length <= prefix.Length + 64
        && SuffixPattern().IsMatch(value[(prefix.Length + 1)..]);

    public static byte[] TextBytes(string? text)
    {
        if (text is null || text.Length > MaximumTextBytes) throw new ReceiptContractException("TextBounds");
        int scalarCount = 0;
        for (int i = 0; i < text.Length; i++, scalarCount++)
        {
            if (char.IsHighSurrogate(text[i]))
            {
                if (i + 1 >= text.Length || !char.IsLowSurrogate(text[i + 1])) throw new ReceiptContractException("InvalidScalar");
                i++;
            }
            else if (char.IsLowSurrogate(text[i])) throw new ReceiptContractException("InvalidScalar");
        }
        if (scalarCount > MaximumTextScalars) throw new ReceiptContractException("TextBounds");
        var bytes = StrictUtf8.GetBytes(text);
        if (bytes.Length > MaximumTextBytes) throw new ReceiptContractException("TextBounds");
        return bytes;
    }

    public static byte[] Encode(AppendOperationV1 request)
    {
        Validate(request);
        using var stream = new MemoryStream();
        stream.Write("LT-AUTH-REVISION-1\0"u8);
        Write(stream, request.ExpectedOwner.WorkspaceNamespace);
        Write(stream, request.ExpectedOwner.AccountId);
        Write(stream, request.OperationId);
        Write(stream, request.ProjectId);
        Write(stream, request.LineId);
        stream.WriteByte(request.Layer == "L1Diplomatic" ? (byte)1 : (byte)2);
        stream.WriteByte(request.RequestedParentRevisionId is null ? (byte)0 : (byte)1);
        if (request.RequestedParentRevisionId is not null) Write(stream, request.RequestedParentRevisionId);
        stream.WriteByte(request.Merge ? (byte)1 : (byte)0);
        Write(stream, request.Text);
        if (stream.Length > MaximumEncodingBytes) throw new ReceiptContractException("EncodingBounds");
        return stream.ToArray();
    }

    public static string Compute(AppendOperationV1 request) => Hex(SHA256.HashData(Encode(request)));
    public static string TextHash(string text) => Hex(SHA256.HashData(TextBytes(text)));
    public static string Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(bytes);

    private static void Write(Stream stream, string text)
    {
        var bytes = StrictUtf8.GetBytes(text);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, checked((uint)bytes.Length));
        stream.Write(length); stream.Write(bytes);
    }

    [GeneratedRegex(@"\A[A-Za-z0-9_.:-]{1,128}\z", RegexOptions.CultureInvariant)]
    private static partial Regex AccountPattern();
    [GeneratedRegex(@"\A[A-Za-z0-9_.:-]{1,63}\z", RegexOptions.CultureInvariant)]
    private static partial Regex SuffixPattern();
}

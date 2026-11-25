using System.Diagnostics;
using System.Text.Json;
using LeviathanText.MutationReceipt.Prototype;

try
{
    if (args.Length == 2 && args[0] == "fingerprint")
    {
        var bytes = ReadBounded(args[1]); var request = MutationFingerprint.Decode(bytes);
        Console.WriteLine(JsonSerializer.Serialize(new
        { code = "Encoded", encodingHex = MutationFingerprint.Hex(MutationFingerprint.Encode(request)), sha256 = MutationFingerprint.Compute(request) }, MutationFingerprint.Json));
        return 0;
    }
    if (args.Length is 6 or 7 && args[0] == "append")
    {
        // Generated proof entry point only. The true continuity value is an explicit modeled
        // admission assumption; this CLI does not detect restored/rolled-back databases.
        var request = MutationFingerprint.Decode(ReadBounded(args[5]));
        var store = new ReceiptStore(args[1], new(args[2], true));
        var actor = new AdmittedActor("account", args[3], long.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture));
        if (args.Length == 7)
        {
            File.WriteAllText(args[6] + ".ready." + Environment.ProcessId, "ready");
            var clock = Stopwatch.StartNew();
            while (!File.Exists(args[6]))
            {
                if (clock.Elapsed > TimeSpan.FromSeconds(10)) throw new ReceiptContractException("GeneratedBarrierDeadline");
                Thread.Sleep(10);
            }
        }
        var outcome = store.Append(actor, request);
        Console.WriteLine(JsonSerializer.Serialize(outcome, MutationFingerprint.Json));
        return outcome.Code == "Committed" ? 0 : 2;
    }
    Console.WriteLine("{\"code\":\"InvalidCommand\"}"); return 2;
}
catch (Exception)
{
    Console.WriteLine("{\"code\":\"PrototypeRefused\"}"); return 2;
}

static byte[] ReadBounded(string path)
{
    var info = new FileInfo(path);
    if (!info.Exists || info.Length > MutationFingerprint.MaximumWireBytes) throw new ReceiptContractException("InvalidRequest");
    var bytes = File.ReadAllBytes(path);
    if (bytes.Length > MutationFingerprint.MaximumWireBytes) throw new ReceiptContractException("InvalidRequest");
    return bytes;
}

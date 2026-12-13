using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Greenbyte.Compiler;

namespace Greenbyte.LanguageServer;

/// <summary>
/// JSON-RPC 2.0 в формате Language Server Protocol поверх любого транспорта (сейчас — HTTP POST /api/lsp).
/// Поддержаны initialize, shutdown, textDocument/completion, hover, signatureHelp и diagnostic.
/// Отличие от полного LSP: сервер без состояния — каждый запрос содержит <c>params.textDocument.text</c>
/// целиком (didOpen/didChange не нужны), что проще масштабировать и безопаснее для публичного API.
/// </summary>
public sealed class LanguageServerHost(LanguageService service)
{
    public const int MaxTextLength = CompilerService.MaxCodeLength;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private sealed class InvalidParams(string message) : Exception(message);

    /// <summary>null — это уведомление (запрос без id), ответа не требуется.</summary>
    public JsonObject? Handle(JsonElement request)
    {
        if (request.ValueKind != JsonValueKind.Object)
            return Error(null, -32600, "Invalid Request: batch and non-object requests are not supported.");

        JsonNode? id = null;
        var hasId = request.TryGetProperty("id", out var idElement) && idElement.ValueKind != JsonValueKind.Null;
        if (hasId)
        {
            if (idElement.ValueKind is not (JsonValueKind.Number or JsonValueKind.String))
                return Error(null, -32600, "Invalid Request: id must be a number or a string.");
            id = JsonNode.Parse(idElement.GetRawText());
        }

        if (!request.TryGetProperty("method", out var methodElement) || methodElement.ValueKind != JsonValueKind.String)
            return Error(id, -32600, "Invalid Request: method is required.");

        var method = methodElement.GetString()!;
        request.TryGetProperty("params", out var args);

        try
        {
            object? result = method switch
            {
                "initialize" => Capabilities(),
                "shutdown" => null,
                "textDocument/completion" => service.Complete(Text(args), Position(args)),
                "textDocument/hover" => service.Hover(Text(args), Position(args)),
                "textDocument/signatureHelp" => service.SignatureHelp(Text(args), Position(args)),
                "textDocument/diagnostic" => new { kind = "full", items = service.Diagnose(Text(args)) },
                _ => throw new MissingMethodException(method)
            };

            return hasId ? Result(id, result) : null;
        }
        catch (MissingMethodException)
        {
            return hasId ? Error(id, -32601, $"Method not found: {method}") : null;
        }
        catch (InvalidParams ex)
        {
            return hasId ? Error(id, -32602, ex.Message) : null;
        }
    }

    private static object Capabilities() => new
    {
        capabilities = new
        {
            completionProvider = new { triggerCharacters = new[] { "." }, resolveProvider = false },
            hoverProvider = true,
            signatureHelpProvider = new { triggerCharacters = new[] { "(", "," } },
            diagnosticProvider = new { interFileDependencies = false, workspaceDiagnostics = false }
        },
        serverInfo = new { name = "Greenbyte.LanguageServer", version = "0.1.0" }
    };

    private static string Text(JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object
            || !args.TryGetProperty("textDocument", out var doc) || doc.ValueKind != JsonValueKind.Object
            || !doc.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.String)
            throw new InvalidParams("params.textDocument.text (string) is required.");

        var value = text.GetString()!;
        if (value.Length > MaxTextLength)
            throw new InvalidParams($"Text is too long (max {MaxTextLength} characters).");
        return value;
    }

    private static LspPosition Position(JsonElement args)
    {
        if (!args.TryGetProperty("position", out var p) || p.ValueKind != JsonValueKind.Object
            || !p.TryGetProperty("line", out var line) || !line.TryGetInt32(out var l)
            || !p.TryGetProperty("character", out var ch) || !ch.TryGetInt32(out var c)
            || l < 0 || c < 0)
            throw new InvalidParams("params.position {line, character} (non-negative integers) is required.");
        return new LspPosition(l, c);
    }

    private static JsonObject Result(JsonNode? id, object? result) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id,
        ["result"] = result is null ? null : JsonSerializer.SerializeToNode(result, Json)
    };

    public static JsonObject Error(JsonNode? id, int code, string message) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id,
        ["error"] = new JsonObject { ["code"] = code, ["message"] = message }
    };
}

using System.Net;
using System.Text;
using System.Text.Json;
using CMusic.Content.Ai;

namespace CMusic.Modules.Music.TestSupport;

/// <summary>
/// 脚本化的模型应答:每次请求按剧本回一轮(文本 / 工具调用),助手对话循环不碰网络也能跑完整条链
/// (工具真的执行、审批卡真的挂起)。剧本用完再有请求直接抛,用例少写一轮会当场暴露。
/// </summary>
public sealed class ScriptedLlmHandler(params AiChatResult[] script) : HttpMessageHandler
{
    private readonly Queue<AiChatResult> _script = new(script);

    /// <summary>接到了几次请求(= 跑了几轮)。</summary>
    public int Requests { get; private set; }

    /// <summary>按剧本回话的模型客户端。</summary>
    public static LlmClient Client(params AiChatResult[] script) =>
        new(new HttpClient(new ScriptedLlmHandler(script)));

    /// <summary>纯文本的一轮。</summary>
    public static AiChatResult Says(string text) => new(text, [], "stop");

    /// <summary>要调工具的一轮(参数按对象序列化成 JSON)。</summary>
    public static AiChatResult Calls(string tool, object arguments, string id = "call_1") =>
        new(null, [new AiToolCall(id, tool, JsonSerializer.Serialize(arguments))], "tool_calls");

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        if (!_script.TryDequeue(out var turn))
        {
            throw new InvalidOperationException($"剧本只有 {script.Length} 轮,第 {Requests} 次请求没得回。");
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(Sse(turn), Encoding.UTF8, "text/event-stream"),
        });
    }

    /// <summary>一轮结果按 OpenAI 流式协议铺成 SSE 帧:内容增量 → 工具调用增量 → 收尾 → [DONE]。</summary>
    private static string Sse(AiChatResult turn)
    {
        var frames = new List<string>();
        if (turn.Content is { } content)
        {
            frames.Add(Frame(new { content }));
        }

        for (var index = 0; index < turn.ToolCalls.Count; index++)
        {
            var call = turn.ToolCalls[index];
            frames.Add(Frame(new
            {
                tool_calls = new[]
                {
                    new { index, id = call.Id, type = "function", function = new { name = call.Name, arguments = call.ArgumentsJson } },
                },
            }));
        }

        frames.Add(JsonSerializer.Serialize(new
        {
            choices = new[] { new { index = 0, delta = new { }, finish_reason = turn.HasToolCalls ? "tool_calls" : "stop" } },
        }));
        return string.Concat(frames.Select(frame => "data: " + frame + "\n\n")) + "data: [DONE]\n\n";
    }

    private static string Frame(object delta) =>
        JsonSerializer.Serialize(new { choices = new[] { new { index = 0, delta, finish_reason = (string?)null } } });
}

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Greenbyte.Compiler;

/// <summary>Совет по улучшению кода. Только подсказка: на оценку не влияет (ТЗ: оценка — по результату).</summary>
public sealed record Advice(string Code, string Message, int Line);

/// <summary>
/// Структурный анализ кода игрока. Советы привязаны к этапу обучения (ТЗ, раздел 3):
/// совет про циклы появляется только когда игрок дошёл до этапа «Циклы» (3).
/// </summary>
public static class CodeAdvisor
{
    public const int LoopsStage = 3;

    public static IReadOnlyList<Advice> Analyze(string code, int stage)
    {
        var result = new List<Advice>();
        if (stage < LoopsStage || string.IsNullOrWhiteSpace(code)) return result;

        var root = CSharpSyntaxTree.ParseText(code).GetRoot();

        foreach (var list in StatementLists(root))
        {
            var texts = list.Select(s => s.NormalizeWhitespace().ToString()).ToList();
            var i = 0;
            while (i < texts.Count)
            {
                var (period, repeats) = BestRepeat(texts, i);
                if (repeats >= 3)
                {
                    var line = list[i].GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    result.Add(period == 1
                        ? new Advice("GBA001", $"Одна и та же команда повторяется {repeats} раза подряд. Цикл for сделает код короче.", line)
                        : new Advice("GBA002", $"Блок из {period} команд повторяется {repeats} раза. Оберни его в цикл.", line));
                    i += period * repeats;
                }
                else
                {
                    i++;
                }
            }
        }

        return result.OrderBy(a => a.Line).ToList();
    }

    /// <summary>Для позиции i находит период 1–3, при котором шаблон повторяется чаще всего.</summary>
    private static (int Period, int Repeats) BestRepeat(IReadOnlyList<string> t, int i)
    {
        var best = (Period: 1, Repeats: 1);
        for (var p = 1; p <= 3; p++)
        {
            if (i + p > t.Count) break;
            var repeats = 1;
            while (i + (repeats + 1) * p <= t.Count && Matches(t, i, i + repeats * p, p)) repeats++;
            // для периода 1 нужна хотя бы 3-кратность, и предпочитаем больший охват
            if (repeats >= 3 && repeats * p > best.Repeats * best.Period) best = (p, repeats);
        }
        return best;
    }

    private static bool Matches(IReadOnlyList<string> t, int a, int b, int length)
    {
        for (var k = 0; k < length; k++)
            if (t[a + k] != t[b + k]) return false;
        return true;
    }

    private static IEnumerable<IReadOnlyList<StatementSyntax>> StatementLists(SyntaxNode root)
    {
        if (root is CompilationUnitSyntax cu)
            yield return cu.Members.OfType<GlobalStatementSyntax>().Select(g => g.Statement).ToList();

        foreach (var block in root.DescendantNodes().OfType<BlockSyntax>())
            yield return block.Statements;
    }
}

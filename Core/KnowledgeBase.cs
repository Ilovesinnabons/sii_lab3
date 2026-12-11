using System.Globalization;
using System.Text.RegularExpressions;

namespace FuzzyLab.Core;

public sealed record Clause(string Variable, string Term)
{
    public override string ToString() => $"{Variable} = {Term}";
}

/// <summary>Нечёткое правило «ЕСЛИ x1 = A1 И/ИЛИ x2 = A2 ... ТО y = B».</summary>
public sealed class Rule
{
    public int Number { get; init; }
    public List<Clause> If { get; } = new();
    public bool UseOr { get; init; }
    public Clause Then { get; init; } = new("", "");

    public override string ToString() =>
        $"ЕСЛИ {string.Join(UseOr ? " ИЛИ " : " И ", If)} ТО {Then}";
}

/// <summary>
/// База знаний: лингвистические переменные и правила. Хранится в текстовом файле:
///   ПЕРЕМЕННАЯ имя; заголовок; min; max; ВХОД|ВЫХОД
///   ТЕРМ переменная; имя; треуг|трап|гаусс; параметры через пробел
///   ПРАВИЛО ЕСЛИ x = A И z = C ТО y = B
/// Строки, начинающиеся с #, — комментарии.
/// </summary>
public sealed class KnowledgeBase
{
    public List<LinguisticVariable> Variables { get; } = new();
    public List<Rule> Rules { get; } = new();

    public IEnumerable<LinguisticVariable> Inputs => Variables.Where(v => !v.IsOutput);
    public LinguisticVariable Output => Variables.Single(v => v.IsOutput);

    public LinguisticVariable GetVariable(string name) =>
        Variables.FirstOrDefault(v => v.Name == name)
        ?? throw new FormatException($"Переменная «{name}» не объявлена");

    public static KnowledgeBase Parse(string text)
    {
        var kb = new KnowledgeBase();
        var lines = text.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            try
            {
                int sp = line.IndexOf(' ');
                string head = (sp < 0 ? line : line[..sp]).ToUpperInvariant();
                string rest = sp < 0 ? "" : line[(sp + 1)..].Trim();
                switch (head)
                {
                    case "ПЕРЕМЕННАЯ": ParseVariable(kb, rest); break;
                    case "ТЕРМ": ParseTerm(kb, rest); break;
                    case "ПРАВИЛО": ParseRule(kb, rest); break;
                    default: throw new FormatException($"неизвестное ключевое слово «{head}»");
                }
            }
            catch (FormatException ex)
            {
                throw new FormatException($"Строка {i + 1}: {ex.Message}");
            }
        }
        kb.Validate();
        return kb;
    }

    private static string[] Fields(string s, int count, string what)
    {
        var f = s.Split(';').Select(x => x.Trim()).ToArray();
        if (f.Length != count) throw new FormatException($"{what}: ожидается {count} полей через «;»");
        return f;
    }

    private static double Num(string s) =>
        double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? v : throw new FormatException($"«{s}» — не число");

    private static void ParseVariable(KnowledgeBase kb, string s)
    {
        var f = Fields(s, 5, "ПЕРЕМЕННАЯ");
        if (kb.Variables.Any(v => v.Name == f[0])) throw new FormatException($"переменная «{f[0]}» уже объявлена");
        string kind = f[4].ToUpperInvariant();
        if (kind != "ВХОД" && kind != "ВЫХОД") throw new FormatException("тип переменной — ВХОД или ВЫХОД");
        double min = Num(f[2]), max = Num(f[3]);
        if (max <= min) throw new FormatException("max должен быть больше min");
        kb.Variables.Add(new LinguisticVariable { Name = f[0], Title = f[1], Min = min, Max = max, IsOutput = kind == "ВЫХОД" });
    }

    private static void ParseTerm(KnowledgeBase kb, string s)
    {
        var f = Fields(s, 4, "ТЕРМ");
        var v = kb.GetVariable(f[0]);
        if (v.Terms.Any(t => t.Name == f[1])) throw new FormatException($"терм «{f[1]}» уже есть у «{v.Name}»");
        MfKind kind = f[2].ToLowerInvariant() switch
        {
            "треуг" or "tri" => MfKind.Triangle,
            "трап" or "trap" => MfKind.Trapezoid,
            "гаусс" or "gauss" => MfKind.Gauss,
            _ => throw new FormatException($"неизвестный вид функции «{f[2]}» (треуг, трап, гаусс)")
        };
        var p = f[3].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Num).ToArray();
        v.Terms.Add(new Term(f[1], kind, p));
    }

    private static void ParseRule(KnowledgeBase kb, string s)
    {
        var tokens = Regex.Replace(s, "=", " = ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int k = 0;
        string Next() => k < tokens.Length ? tokens[k++] : throw new FormatException("правило оборвано");
        Clause ReadClause()
        {
            string v = Next();
            if (Next() != "=") throw new FormatException($"после «{v}» ожидается «=»");
            return new Clause(v, Next());
        }

        if (Next().ToUpperInvariant() != "ЕСЛИ") throw new FormatException("правило начинается с ЕСЛИ");
        var conds = new List<Clause> { ReadClause() };
        string? conn = null;
        while (true)
        {
            string w = Next().ToUpperInvariant();
            if (w == "ТО") break;
            if (w != "И" && w != "ИЛИ") throw new FormatException($"ожидается И, ИЛИ или ТО, а не «{w}»");
            if (conn != null && conn != w) throw new FormatException("в одном правиле нельзя смешивать И и ИЛИ");
            conn = w;
            conds.Add(ReadClause());
        }
        var then = ReadClause();
        if (k != tokens.Length) throw new FormatException("лишний текст после заключения");

        var rule = new Rule { Number = kb.Rules.Count + 1, UseOr = conn == "ИЛИ", Then = then };
        rule.If.AddRange(conds);
        kb.Rules.Add(rule);
    }

    private void Validate()
    {
        if (Variables.Count(v => v.IsOutput) != 1) throw new FormatException("Нужна ровно одна выходная переменная");
        if (!Inputs.Any()) throw new FormatException("Нет входных переменных");
        foreach (var v in Variables.Where(v => v.Terms.Count == 0))
            throw new FormatException($"У переменной «{v.Name}» нет термов");
        if (Rules.Count == 0) throw new FormatException("Нет правил");
        foreach (var r in Rules)
        {
            foreach (var c in r.If)
            {
                var v = GetVariable(c.Variable);
                if (v.IsOutput) throw new FormatException($"Правило {r.Number}: в посылке выходная переменная «{v.Name}»");
                v.GetTerm(c.Term);
            }
            var o = GetVariable(r.Then.Variable);
            if (!o.IsOutput) throw new FormatException($"Правило {r.Number}: в заключении должна быть выходная переменная");
            o.GetTerm(r.Then.Term);
        }
    }
}

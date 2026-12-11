using System.Globalization;

namespace FuzzyLab.Core;

/// <summary>Вид функции принадлежности.</summary>
public enum MfKind { Triangle, Trapezoid, Gauss }

/// <summary>Терм лингвистической переменной (нечёткое множество на универсуме переменной).</summary>
public sealed class Term
{
    public string Name { get; }
    public MfKind Kind { get; }
    public double[] P { get; }

    public Term(string name, MfKind kind, double[] p)
    {
        int need = kind switch { MfKind.Triangle => 3, MfKind.Trapezoid => 4, _ => 2 };
        if (p.Length != need)
            throw new FormatException($"Терм «{name}»: для этого вида функции нужно {need} параметра(ов), задано {p.Length}");
        for (int i = 1; i < p.Length && kind != MfKind.Gauss; i++)
            if (p[i] < p[i - 1])
                throw new FormatException($"Терм «{name}»: параметры должны идти по неубыванию");
        if (kind == MfKind.Gauss && p[1] <= 0)
            throw new FormatException($"Терм «{name}»: ширина гауссовой функции должна быть > 0");
        Name = name;
        Kind = kind;
        P = p;
    }

    /// <summary>Степень принадлежности точки x.</summary>
    public double Mu(double x) => Kind switch
    {
        MfKind.Triangle => Trap(x, P[0], P[1], P[1], P[2]),
        MfKind.Trapezoid => Trap(x, P[0], P[1], P[2], P[3]),
        _ => Math.Exp(-0.5 * Math.Pow((x - P[0]) / P[1], 2))
    };

    private static double Trap(double x, double a, double b, double c, double d)
    {
        if (x < a || x > d) return 0;
        if (x >= b && x <= c) return 1;
        if (x < b) return (x - a) / (b - a);
        return (d - x) / (d - c);
    }

    public string Describe()
    {
        string kind = Kind switch { MfKind.Triangle => "треуг.", MfKind.Trapezoid => "трапец.", _ => "гаусс." };
        return $"{kind} ({string.Join("; ", P.Select(v => v.ToString("0.##", CultureInfo.GetCultureInfo("ru-RU"))))})";
    }
}

/// <summary>Лингвистическая переменная: имя, универсум [Min; Max] и набор термов.</summary>
public sealed class LinguisticVariable
{
    public string Name { get; init; } = "";
    public string Title { get; init; } = "";
    public double Min { get; init; }
    public double Max { get; init; }
    public bool IsOutput { get; init; }
    public List<Term> Terms { get; } = new();

    public Term GetTerm(string name) =>
        Terms.FirstOrDefault(t => t.Name == name)
        ?? throw new FormatException($"У переменной «{Name}» нет терма «{name}»");

    /// <summary>Равномерная сетка из n точек на универсуме.</summary>
    public double[] Grid(int n)
    {
        var g = new double[n];
        for (int i = 0; i < n; i++) g[i] = Min + (Max - Min) * i / (n - 1);
        return g;
    }

    /// <summary>Терм с наибольшей степенью принадлежности значения x.</summary>
    public (Term term, double mu) BestTerm(double x) =>
        Terms.Select(t => (t, t.Mu(x))).MaxBy(p => p.Item2);
}

/// <summary>Нечёткое входное значение: чёткое (синглтон) при Spread = 0, иначе треугольное «около Value».</summary>
public sealed class FuzzyInput
{
    public double Value { get; set; }
    public double Spread { get; set; }

    public bool IsCrisp => Spread <= 0;

    public double Mu(double x) =>
        IsCrisp ? (x == Value ? 1 : 0) : Math.Max(0, 1 - Math.Abs(x - Value) / Spread);

    /// <summary>Точки, по которым берётся sup в композиции: сетка переменной плюс сама точка Value.</summary>
    public double[] SupportPoints(LinguisticVariable v, int n)
    {
        if (IsCrisp) return new[] { Value };
        return v.Grid(n).Append(Value).Where(x => Mu(x) > 0).Distinct().OrderBy(x => x).ToArray();
    }
}

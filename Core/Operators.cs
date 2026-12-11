namespace FuzzyLab.Core;

/// <summary>Нечёткие импликации I(a, b): a — истинность посылки, b — степень принадлежности заключению.</summary>
public enum Implication { Mamdani, Larsen, Lukasiewicz, Godel, KleeneDienes, Zadeh }

/// <summary>Оператор агрегации выходов правил. Auto: max для конъюнктивных импликаций, min для «настоящих».</summary>
public enum Aggregation { Auto, Max, Min, BoundedSum, ProbSum }

/// <summary>Т-норма: используется в композиции (max-min / max-prod) и для связки И.</summary>
public enum TNorm { Min, Prod }

public enum Mechanism
{
    /// <summary>Композиционный: строим общее нечёткое отношение R по всем правилам, затем B' = A' ∘ R.</summary>
    CompositionRelation,
    /// <summary>Композиционный: B'_i = A' ∘ R_i для каждого правила, затем агрегация B'_i.</summary>
    CompositionPerRule,
    /// <summary>По уровням истинности предпосылок: α_i, затем B'_i(y) = I(α_i, B_i(y)), агрегация.</summary>
    TruthLevels
}

public enum Defuzzification
{
    /// <summary>Центр тяжести.</summary>
    Centroid,
    /// <summary>Центр тяжести после вычитания постоянного уровня неопределённости min B'(y).</summary>
    CentroidNoFloor,
    /// <summary>Среднее максимумов.</summary>
    MeanOfMaxima
}

public static class Ops
{
    public static readonly Implication[] AllImplications = Enum.GetValues<Implication>();

    public static double Imp(Implication i, double a, double b) => i switch
    {
        Implication.Mamdani => Math.Min(a, b),
        Implication.Larsen => a * b,
        Implication.Lukasiewicz => Math.Min(1, 1 - a + b),
        Implication.Godel => a <= b ? 1 : b,
        Implication.KleeneDienes => Math.Max(1 - a, b),
        Implication.Zadeh => Math.Max(Math.Min(a, b), 1 - a),
        _ => throw new ArgumentOutOfRangeException(nameof(i))
    };

    /// <summary>Конъюнктивные «импликации» (Мамдани, Ларсен) объединяются по max, остальные — по min.</summary>
    public static bool IsConjunctive(Implication i) => i is Implication.Mamdani or Implication.Larsen;

    public static Aggregation Resolve(Aggregation a, Implication i) =>
        a != Aggregation.Auto ? a : IsConjunctive(i) ? Aggregation.Max : Aggregation.Min;

    public static double Agg(Aggregation a, double x, double y) => a switch
    {
        Aggregation.Max => Math.Max(x, y),
        Aggregation.Min => Math.Min(x, y),
        Aggregation.BoundedSum => Math.Min(1, x + y),
        Aggregation.ProbSum => x + y - x * y,
        _ => throw new ArgumentOutOfRangeException(nameof(a), "сначала вызовите Resolve")
    };

    /// <summary>Нейтральный элемент агрегации (с него начинается свёртка).</summary>
    public static double AggStart(Aggregation a) => a == Aggregation.Min ? 1 : 0;

    public static double T(TNorm t, double a, double b) => t == TNorm.Min ? Math.Min(a, b) : a * b;

    public static string Title(Implication i) => i switch
    {
        Implication.Mamdani => "Мамдани (min)",
        Implication.Larsen => "Ларсена (prod)",
        Implication.Lukasiewicz => "Лукасевича",
        Implication.Godel => "Гёделя",
        Implication.KleeneDienes => "Клини — Дайнса",
        _ => "Заде"
    };

    public static string Formula(Implication i) => i switch
    {
        Implication.Mamdani => "min(a, b)",
        Implication.Larsen => "a·b",
        Implication.Lukasiewicz => "min(1, 1 − a + b)",
        Implication.Godel => "1, если a ≤ b, иначе b",
        Implication.KleeneDienes => "max(1 − a, b)",
        _ => "max(min(a, b), 1 − a)"
    };

    public static string Title(Aggregation a) => a switch
    {
        Aggregation.Auto => "авто (по типу импликации)",
        Aggregation.Max => "max",
        Aggregation.Min => "min",
        Aggregation.BoundedSum => "ограниченная сумма",
        _ => "вероятностная сумма"
    };

    public static string Title(Mechanism m) => m switch
    {
        Mechanism.CompositionRelation => "Композиционный: общее отношение R",
        Mechanism.CompositionPerRule => "Композиционный: по каждому правилу",
        _ => "По уровням истинности предпосылок"
    };

    public static string Title(Defuzzification d) => d switch
    {
        Defuzzification.Centroid => "центр тяжести",
        Defuzzification.CentroidNoFloor => "центр тяжести без уровня неопределённости",
        _ => "среднее максимумов"
    };

    public static string Short(Mechanism m) => m switch
    {
        Mechanism.CompositionRelation => "Композиция, общее R",
        Mechanism.CompositionPerRule => "Композиция по правилам",
        _ => "Уровни истинности"
    };
}

namespace FuzzyLab.Core;

public sealed class InferenceSettings
{
    public Mechanism Mechanism { get; set; } = Mechanism.TruthLevels;
    public Implication Implication { get; set; } = Implication.Mamdani;
    public Aggregation Aggregation { get; set; } = Aggregation.Auto;
    /// <summary>Т-норма композиции: Min — max-min композиция, Prod — max-prod.</summary>
    public TNorm Composition { get; set; } = TNorm.Min;
    /// <summary>Т-норма для связки И в посылках.</summary>
    public TNorm And { get; set; } = TNorm.Min;
    public Defuzzification Defuzz { get; set; } = Defuzzification.Centroid;
    /// <summary>Число точек дискретизации универсумов.</summary>
    public int GridSize { get; set; } = 201;

    public InferenceSettings Clone() => (InferenceSettings)MemberwiseClone();
}

public sealed class RuleTrace
{
    public Rule Rule { get; init; } = null!;
    /// <summary>Уровень истинности посылки (для композиционных механизмов — высота A' ∩ A_i, справочно).</summary>
    public double Alpha { get; init; }
    /// <summary>Вывод по отдельному правилу B'_i(y); null для механизма с общим отношением.</summary>
    public double[]? Output { get; init; }
}

public sealed class InferenceResult
{
    public double[] Y { get; init; } = Array.Empty<double>();
    public double[] Mu { get; init; } = Array.Empty<double>();
    /// <summary>Дефаззифицированный выход выбранным методом; NaN, если B' пусто.</summary>
    public double Value { get; init; }
    /// <summary>Постоянный «уровень неопределённости» min_y B'(y) (> 0 бывает у импликаций Лукасевича, Клини — Дайнса, Заде).</summary>
    public double Floor => Mu.Length == 0 ? 0 : Mu.Min();
    public Aggregation AggregationUsed { get; init; }
    public List<RuleTrace> Rules { get; init; } = new();
}

/// <summary>Нечёткий логический вывод тремя механизмами.</summary>
public static class InferenceEngine
{
    public static bool SupportsComposition(KnowledgeBase kb) =>
        kb.Inputs.Count() == 1 && kb.Rules.All(r => r.If.Count == 1);

    public static InferenceResult Infer(KnowledgeBase kb, IReadOnlyDictionary<string, FuzzyInput> inputs, InferenceSettings s)
    {
        foreach (var v in kb.Inputs)
            if (!inputs.ContainsKey(v.Name)) throw new ArgumentException($"Не задано значение «{v.Name}»");

        var outVar = kb.Output;
        double[] y = outVar.Grid(s.GridSize);
        // B_i(y) — заключения правил на сетке выходной переменной
        var b = kb.Rules.Select(r => y.Select(outVar.GetTerm(r.Then.Term).Mu).ToArray()).ToList();
        var agg = Ops.Resolve(s.Aggregation, s.Implication);

        return s.Mechanism == Mechanism.TruthLevels
            ? ByTruthLevels(kb, inputs, s, y, b, agg)
            : ByComposition(kb, inputs, s, y, b, agg);
    }

    /// <summary>Уровень истинности одного условия «x = A»: sup_x T(A'(x), A(x)); для чёткого входа — A(x0).</summary>
    public static double ClauseTruth(LinguisticVariable v, Term term, FuzzyInput input, InferenceSettings s)
    {
        double best = 0;
        foreach (double x in input.SupportPoints(v, s.GridSize))
            best = Math.Max(best, Ops.T(s.Composition, input.IsCrisp ? 1 : input.Mu(x), term.Mu(x)));
        return best;
    }

    public static double RuleTruth(KnowledgeBase kb, Rule r, IReadOnlyDictionary<string, FuzzyInput> inputs, InferenceSettings s)
    {
        double alpha = r.UseOr ? 0 : 1;
        foreach (var c in r.If)
        {
            var v = kb.GetVariable(c.Variable);
            double t = ClauseTruth(v, v.GetTerm(c.Term), inputs[c.Variable], s);
            alpha = r.UseOr ? Math.Max(alpha, t) : Ops.T(s.And, alpha, t);
        }
        return alpha;
    }

    private static InferenceResult ByTruthLevels(KnowledgeBase kb, IReadOnlyDictionary<string, FuzzyInput> inputs,
        InferenceSettings s, double[] y, List<double[]> b, Aggregation agg)
    {
        var mu = Enumerable.Repeat(Ops.AggStart(agg), y.Length).ToArray();
        var traces = new List<RuleTrace>();
        for (int i = 0; i < kb.Rules.Count; i++)
        {
            double alpha = RuleTruth(kb, kb.Rules[i], inputs, s);
            var bi = new double[y.Length];
            for (int j = 0; j < y.Length; j++)
            {
                bi[j] = Ops.Imp(s.Implication, alpha, b[i][j]);
                mu[j] = Ops.Agg(agg, mu[j], bi[j]);
            }
            traces.Add(new RuleTrace { Rule = kb.Rules[i], Alpha = alpha, Output = bi });
        }
        return new InferenceResult { Y = y, Mu = mu, Value = Defuzzify(y, mu, s.Defuzz), AggregationUsed = agg, Rules = traces };
    }

    /// <summary>
    /// Композиционное правило вывода Заде B'(y) = sup_x T(A'(x), R(x, y)), R_i(x, y) = I(A_i(x), B_i(y)).
    /// Реализовано для одной входной переменной.
    /// </summary>
    private static InferenceResult ByComposition(KnowledgeBase kb, IReadOnlyDictionary<string, FuzzyInput> inputs,
        InferenceSettings s, double[] y, List<double[]> b, Aggregation agg)
    {
        if (!SupportsComposition(kb))
            throw new InvalidOperationException("Композиционные механизмы реализованы для систем с одной входной переменной");

        var xv = kb.Inputs.Single();
        var input = inputs[xv.Name];
        double[] xs = input.SupportPoints(xv, s.GridSize);
        double[] ax = xs.Select(x => input.IsCrisp ? 1 : input.Mu(x)).ToArray();          // A'(x)
        var ai = kb.Rules.Select(r => xs.Select(xv.GetTerm(r.If[0].Term).Mu).ToArray()).ToList(); // A_i(x)

        var mu = new double[y.Length];
        var traces = new List<RuleTrace>();

        if (s.Mechanism == Mechanism.CompositionRelation)
        {
            // R(x, y) = Agg_i I(A_i(x), B_i(y)); B'(y) = max_x T(A'(x), R(x, y))
            for (int j = 0; j < y.Length; j++)
            {
                double best = 0;
                for (int k = 0; k < xs.Length; k++)
                {
                    double r = Ops.AggStart(agg);
                    for (int i = 0; i < kb.Rules.Count; i++)
                        r = Ops.Agg(agg, r, Ops.Imp(s.Implication, ai[i][k], b[i][j]));
                    best = Math.Max(best, Ops.T(s.Composition, ax[k], r));
                }
                mu[j] = best;
            }
            for (int i = 0; i < kb.Rules.Count; i++)
                traces.Add(new RuleTrace { Rule = kb.Rules[i], Alpha = Height(ax, ai[i], s.Composition) });
        }
        else
        {
            // B'_i(y) = max_x T(A'(x), I(A_i(x), B_i(y))); B' = Agg_i B'_i
            Array.Fill(mu, Ops.AggStart(agg));
            for (int i = 0; i < kb.Rules.Count; i++)
            {
                var bi = new double[y.Length];
                for (int j = 0; j < y.Length; j++)
                {
                    double best = 0;
                    for (int k = 0; k < xs.Length; k++)
                        best = Math.Max(best, Ops.T(s.Composition, ax[k], Ops.Imp(s.Implication, ai[i][k], b[i][j])));
                    bi[j] = best;
                    mu[j] = Ops.Agg(agg, mu[j], best);
                }
                traces.Add(new RuleTrace { Rule = kb.Rules[i], Alpha = Height(ax, ai[i], s.Composition), Output = bi });
            }
        }
        return new InferenceResult { Y = y, Mu = mu, Value = Defuzzify(y, mu, s.Defuzz), AggregationUsed = agg, Rules = traces };
    }

    private static double Height(double[] ax, double[] ai, TNorm t)
    {
        double h = 0;
        for (int k = 0; k < ax.Length; k++) h = Math.Max(h, Ops.T(t, ax[k], ai[k]));
        return h;
    }

    public static double Defuzzify(double[] y, double[] mu, Defuzzification d)
    {
        switch (d)
        {
            case Defuzzification.CentroidNoFloor:
                double floor = mu.Min();
                return Centroid(y, mu.Select(m => m - floor).ToArray());
            case Defuzzification.MeanOfMaxima:
                double top = mu.Max();
                if (top < 1e-12) return double.NaN;
                var ys = y.Where((_, j) => mu[j] >= top - 1e-9).ToArray();
                return ys.Average();
            default:
                return Centroid(y, mu);
        }
    }

    /// <summary>Дефаззификация методом центра тяжести (дискретный вариант).</summary>
    public static double Centroid(double[] y, double[] mu)
    {
        double num = 0, den = 0;
        for (int j = 0; j < y.Length; j++) { num += y[j] * mu[j]; den += mu[j]; }
        return den > 1e-12 ? num / den : double.NaN;
    }

    /// <summary>Характеристика «вход — выход» системы с одним входом: центр тяжести при чётком x на сетке.</summary>
    public static (double[] x, double[] y) Characteristic(KnowledgeBase kb, InferenceSettings s, double spread, int points = 81)
    {
        var xv = kb.Inputs.First();
        double[] xs = xv.Grid(points);
        double[] ys = xs.Select(x =>
            Infer(kb, new Dictionary<string, FuzzyInput> { [xv.Name] = new() { Value = x, Spread = spread } }, s).Value).ToArray();
        return (xs, ys);
    }
}

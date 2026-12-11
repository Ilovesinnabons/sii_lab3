using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Components;

namespace FuzzyLab.Components;

/// <summary>Простейший построитель графиков в SVG (оси, сетка, линии, подписи).</summary>
public sealed class SvgPlot
{
    public static readonly string[] Palette =
        { "#2563eb", "#dc2626", "#16a34a", "#9333ea", "#ea580c", "#0891b2", "#be185d", "#4d7c0f", "#475569" };

    private readonly double _w, _h, _x0, _x1, _y0, _y1;
    private const double L = 44, R = 12, T = 22, B = 32;
    private readonly StringBuilder _body = new();
    private readonly List<(string color, string text, bool dash)> _legend = new();

    public string? XLabel { get; set; }
    public string? YLabel { get; set; }
    /// <summary>Легенда в левом верхнем углу (по умолчанию — в правом).</summary>
    public bool LegendLeft { get; set; }

    public SvgPlot(double xmin, double xmax, double ymin, double ymax, double width = 560, double height = 210)
    {
        _x0 = xmin; _x1 = xmax; _y0 = ymin; _y1 = ymax; _w = width; _h = height;
    }

    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private double Px(double x) => L + (x - _x0) / (_x1 - _x0) * (_w - L - R);
    private double Py(double y) => _h - B - (y - _y0) / (_y1 - _y0) * (_h - T - B);

    public SvgPlot Line(double[] xs, double[] ys, string color, double width = 1.6, bool dash = false,
        string? legend = null, double fillOpacity = 0)
    {
        var pts = new StringBuilder();
        for (int i = 0; i < xs.Length; i++)
        {
            if (double.IsNaN(ys[i])) continue;
            pts.Append(F(Px(xs[i]))).Append(',').Append(F(Py(Math.Clamp(ys[i], _y0, _y1)))).Append(' ');
        }
        if (fillOpacity > 0 && xs.Length > 1)
            _body.Append($"<polygon points=\"{F(Px(xs[0]))},{F(Py(_y0))} {pts}{F(Px(xs[^1]))},{F(Py(_y0))}\" fill=\"{color}\" fill-opacity=\"{F(fillOpacity)}\" stroke=\"none\"/>");
        _body.Append($"<polyline points=\"{pts}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"{F(width)}\"" +
                     (dash ? " stroke-dasharray=\"4 3\"" : "") + " stroke-linejoin=\"round\"/>");
        if (legend != null) _legend.Add((color, legend, dash));
        return this;
    }

    public SvgPlot VLine(double x, string color, string? label = null)
    {
        if (double.IsNaN(x)) return this;
        _body.Append($"<line x1=\"{F(Px(x))}\" x2=\"{F(Px(x))}\" y1=\"{F(Py(_y0))}\" y2=\"{F(Py(_y1))}\" stroke=\"{color}\" stroke-width=\"1.5\" stroke-dasharray=\"5 3\"/>");
        if (label != null)
        {
            bool right = Px(x) > _w * 0.75;
            _body.Append($"<text x=\"{F(Px(x) + (right ? -4 : 4))}\" y=\"{F(T + 10)}\" font-size=\"11\" fill=\"{color}\" text-anchor=\"{(right ? "end" : "start")}\">{Esc(label)}</text>");
        }
        return this;
    }

    public SvgPlot Points(IEnumerable<(double x, double y)> pts, string color, double r = 3.2, bool hollow = false, string? legend = null)
    {
        foreach (var (x, y) in pts)
            _body.Append($"<circle cx=\"{F(Px(x))}\" cy=\"{F(Py(y))}\" r=\"{F(r)}\" " +
                         (hollow ? $"fill=\"white\" stroke=\"{color}\" stroke-width=\"1.5\"" : $"fill=\"{color}\"") + "/>");
        if (legend != null) _legend.Add((color, legend, false));
        return this;
    }

    public SvgPlot Label(double x, double y, string text, string color, int size = 11, string anchor = "middle")
    {
        if (anchor == "middle")
        {
            double half = text.Length * size * 0.29;
            double px = Math.Clamp(Px(x), L + half, _w - R - half);
            _body.Append($"<text x=\"{F(px)}\" y=\"{F(Py(y))}\" font-size=\"{size}\" fill=\"{color}\" text-anchor=\"middle\">{Esc(text)}</text>");
            return this;
        }
        _body.Append($"<text x=\"{F(Px(x))}\" y=\"{F(Py(y))}\" font-size=\"{size}\" fill=\"{color}\" text-anchor=\"{anchor}\">{Esc(text)}</text>");
        return this;
    }

    private static string Esc(string s) => WebUtility.HtmlEncode(s);

    private static double[] Ticks(double a, double b, int target = 6)
    {
        double span = b - a, raw = span / target, mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double step = new[] { 1, 2, 2.5, 5, 10 }.Select(m => m * mag).First(s => s >= raw);
        var res = new List<double>();
        for (double t = Math.Ceiling(a / step) * step; t <= b + step * 1e-6; t += step) res.Add(Math.Round(t, 10));
        return res.ToArray();
    }

    public MarkupString Render()
    {
        var sb = new StringBuilder();
        sb.Append($"<svg viewBox=\"0 0 {F(_w)} {F(_h)}\" class=\"plot\" xmlns=\"http://www.w3.org/2000/svg\" font-family=\"Segoe UI, Arial, sans-serif\">");
        foreach (double t in Ticks(_x0, _x1))
        {
            sb.Append($"<line x1=\"{F(Px(t))}\" x2=\"{F(Px(t))}\" y1=\"{F(Py(_y0))}\" y2=\"{F(Py(_y1))}\" stroke=\"#e5e7eb\"/>");
            sb.Append($"<text x=\"{F(Px(t))}\" y=\"{F(_h - B + 14)}\" font-size=\"10\" fill=\"#6b7280\" text-anchor=\"middle\">{t.ToString("0.##", CultureInfo.GetCultureInfo("ru-RU"))}</text>");
        }
        foreach (double t in Ticks(_y0, _y1, 4))
        {
            sb.Append($"<line x1=\"{F(L)}\" x2=\"{F(_w - R)}\" y1=\"{F(Py(t))}\" y2=\"{F(Py(t))}\" stroke=\"#e5e7eb\"/>");
            sb.Append($"<text x=\"{F(L - 5)}\" y=\"{F(Py(t) + 3)}\" font-size=\"10\" fill=\"#6b7280\" text-anchor=\"end\">{t.ToString("0.##", CultureInfo.GetCultureInfo("ru-RU"))}</text>");
        }
        sb.Append($"<rect x=\"{F(L)}\" y=\"{F(T)}\" width=\"{F(_w - L - R)}\" height=\"{F(_h - T - B)}\" fill=\"none\" stroke=\"#9ca3af\"/>");
        sb.Append(_body);
        if (XLabel != null)
            sb.Append($"<text x=\"{F(_w - R)}\" y=\"{F(_h - 3)}\" font-size=\"11\" fill=\"#374151\" text-anchor=\"end\">{Esc(XLabel)}</text>");
        if (YLabel != null)
            sb.Append($"<text x=\"4\" y=\"12\" font-size=\"11\" fill=\"#374151\">{Esc(YLabel)}</text>");
        double ly = T + 10;
        double lx = LegendLeft ? L + 8 : _w - R - 150;
        if (_legend.Count > 0)
            sb.Append($"<rect x=\"{F(lx - 4)}\" y=\"{F(T + 2)}\" width=\"146\" height=\"{F(_legend.Count * 15 + 4)}\" fill=\"white\" fill-opacity=\"0.9\" stroke=\"#e5e7eb\"/>");
        foreach (var (color, text, dash) in _legend)
        {
            sb.Append($"<line x1=\"{F(lx)}\" x2=\"{F(lx + 18)}\" y1=\"{F(ly)}\" y2=\"{F(ly)}\" stroke=\"{color}\" stroke-width=\"2\"" + (dash ? " stroke-dasharray=\"4 3\"" : "") + "/>");
            sb.Append($"<text x=\"{F(lx + 23)}\" y=\"{F(ly + 4)}\" font-size=\"11\" fill=\"#111827\">{Esc(text)}</text>");
            ly += 15;
        }
        sb.Append("</svg>");
        return new MarkupString(sb.ToString());
    }
}

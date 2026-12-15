namespace NutriApp.Mobile.Vistas;

/// <summary>
/// ACT-23.1 · Los vasos de la meta dibujados a mano (antes eran Path dentro de un FlexLayout: quedaban corridos a la
/// izquierda, el primero se recortaba y dejaban un hueco debajo). Ahora:
/// <list type="bullet">
/// <item>se reparten centrados en el ancho que haya y cambian de tamaño para caber (si no caben, van en 2 filas);</item>
/// <item>el agua tiene una ola arriba, degradado y un brillo; el siguiente vaso por llenar tiene el borde punteado;</item>
/// <item>los vasos extra (después de la meta) tienen el borde verde.</item>
/// </list>
/// Cada vaso guarda su nivel (0 a 1) para que AguaPage anime el que se acaba de llenar.
/// </summary>
public sealed class VasosDibujo : IDrawable
{
    private const float Separacion = 10f;
    private const float AnchoMin = 24f, AnchoMax = 40f;
    private const float Proporcion = 1.3f;   // alto / ancho de cada vaso

    private static readonly Color Contorno = Color.FromArgb("#2B7BB9");
    private static readonly Color ContornoVacio = Color.FromArgb("#B5D3EA");
    private static readonly Color FondoVacio = Color.FromArgb("#F2F8FD");
    private static readonly Color AguaArriba = Color.FromArgb("#7CC6F2");
    private static readonly Color AguaAbajo = Color.FromArgb("#2E8FD8");
    private static readonly Color Extra = Color.FromArgb("#2E6B3C");

    private float[] _niveles = [];

    public int Meta { get; private set; }
    public int Total => _niveles.Length;

    /// <summary>Pone los vasos sin animación (al abrir la pestaña o al recargar).</summary>
    public void Poner(int llenos, int meta, int total)
    {
        Meta = meta;
        _niveles = Enumerable.Range(0, Math.Max(total, 0)).Select(i => i < llenos ? 1f : 0f).ToArray();
    }

    public void Nivel(int indice, float nivel)
    {
        if (indice >= 0 && indice < _niveles.Length)
            _niveles[indice] = Math.Clamp(nivel, 0f, 1f);
    }

    /// <summary>Cuánto alto necesita la fila de vasos para un ancho dado.</summary>
    public double AltoPara(double ancho)
    {
        var (_, alto, filas, _) = Medidas((float)ancho);
        return filas == 0 ? 0 : filas * alto + (filas - 1) * Separacion + 8;   // + 8: espacio para el borde
    }

    private (float ancho, float alto, int filas, int porFila) Medidas(float anchoDisponible)
    {
        var n = _niveles.Length;
        if (n == 0 || anchoDisponible <= 0)
            return (0, 0, 0, 0);
        var porFila = n;
        var w = (anchoDisponible - 8 - Separacion * (porFila - 1)) / porFila;
        if (w < AnchoMin)
        {
            porFila = (int)Math.Ceiling(n / 2.0);
            w = (anchoDisponible - 8 - Separacion * (porFila - 1)) / porFila;
        }
        w = Math.Clamp(w, AnchoMin * 0.8f, AnchoMax);
        var filas = (int)Math.Ceiling(n / (double)porFila);
        return (w, w * Proporcion, filas, porFila);
    }

    public void Draw(ICanvas canvas, RectF rect)
    {
        var (w, h, filas, porFila) = Medidas(rect.Width);
        if (filas == 0)
            return;
        var siguiente = Array.FindIndex(_niveles, v => v < 0.999f);
        for (var i = 0; i < _niveles.Length; i++)
        {
            var fila = i / porFila;
            var enFila = Math.Min(porFila, _niveles.Length - fila * porFila);
            var anchoFila = enFila * w + (enFila - 1) * Separacion;
            var x = rect.X + (rect.Width - anchoFila) / 2 + (i % porFila) * (w + Separacion);
            var y = rect.Y + 4 + fila * (h + Separacion);
            DibujarVaso(canvas, new RectF(x, y, w, h), _niveles[i], i >= Meta, i == siguiente && i < Meta);
        }
    }

    private static PathF FormaVaso(RectF r)
    {
        // Vaso que se angosta hacia abajo, con las esquinas de abajo redondeadas
        var abajo = r.Width * 0.14f;
        var radio = r.Width * 0.14f;
        var p = new PathF();
        p.MoveTo(r.Left, r.Top);
        p.LineTo(r.Right, r.Top);
        p.LineTo(r.Right - abajo, r.Bottom - radio);
        p.QuadTo(r.Right - abajo - radio * 0.15f, r.Bottom, r.Right - abajo - radio, r.Bottom);
        p.LineTo(r.Left + abajo + radio, r.Bottom);
        p.QuadTo(r.Left + abajo + radio * 0.15f, r.Bottom, r.Left + abajo, r.Bottom - radio);
        p.Close();
        return p;
    }

    private static void DibujarVaso(ICanvas canvas, RectF r, float nivel, bool extra, bool esSiguiente)
    {
        var forma = FormaVaso(r);

        canvas.SaveState();
        canvas.FillColor = FondoVacio;
        canvas.FillPath(forma);

        if (nivel > 0.001f)
        {
            canvas.ClipPath(forma);
            // El agua llega hasta el 85 % del vaso; arriba, una ola suave
            var tope = r.Bottom - r.Height * 0.85f * nivel;
            var ola = Math.Min(r.Height * 0.05f, 3f);
            var agua = new PathF();
            agua.MoveTo(r.Left - 2, tope);
            agua.CurveTo(r.Left + r.Width * 0.3f, tope - ola, r.Left + r.Width * 0.6f, tope + ola, r.Right + 2, tope - ola * 0.3f);
            agua.LineTo(r.Right + 2, r.Bottom + 2);
            agua.LineTo(r.Left - 2, r.Bottom + 2);
            agua.Close();
            var degradado = new LinearGradientPaint
            {
                StartColor = AguaArriba,
                EndColor = AguaAbajo,
                StartPoint = new Point(0.5, 0),
                EndPoint = new Point(0.5, 1),
            };
            canvas.SetFillPaint(degradado, new RectF(r.Left, tope, r.Width, r.Bottom - tope));
            canvas.FillPath(agua);

            // Brillo a la izquierda
            canvas.FillColor = Colors.White.WithAlpha(0.35f);
            canvas.FillRoundedRectangle(r.Left + r.Width * 0.2f, tope + r.Height * 0.08f, r.Width * 0.09f,
                Math.Max(0, r.Bottom - tope - r.Height * 0.2f), r.Width * 0.05f);
        }
        canvas.RestoreState();

        canvas.SaveState();
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeSize = 2.2f;
        canvas.StrokeColor = extra ? Extra : nivel > 0.001f ? Contorno : esSiguiente ? Contorno.WithAlpha(0.7f) : ContornoVacio;
        // Borde de arriba un poco más grueso (como el labio del vaso); va antes del punteado
        canvas.StrokeSize = 3f;
        canvas.DrawLine(r.Left, r.Top, r.Right, r.Top);
        canvas.StrokeSize = 2.2f;
        if (esSiguiente && nivel <= 0.001f)
            canvas.StrokeDashPattern = [4f, 3f];
        canvas.DrawPath(forma);
        canvas.RestoreState();
    }
}

/// <summary>ACT-23.1 · Anillo de progreso del agua de hoy (el número va en un Label encima, con la fuente de la app).</summary>
public sealed class AnilloAguaDibujo : IDrawable
{
    private static readonly Color Pista = Color.FromArgb("#D6E9F7");
    private static readonly Color Agua = Color.FromArgb("#2E8FD8");
    private static readonly Color Cumplida = Color.FromArgb("#2E6B3C");

    public float Progreso { get; set; }

    public void Draw(ICanvas canvas, RectF rect)
    {
        const float grosor = 8f;
        var lado = Math.Min(rect.Width, rect.Height) - grosor;
        var x = rect.Center.X - lado / 2;
        var y = rect.Center.Y - lado / 2;

        canvas.StrokeSize = grosor;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeColor = Pista;
        canvas.DrawEllipse(x, y, lado, lado);

        var p = Math.Clamp(Progreso, 0f, 1f);
        if (p <= 0.001f)
            return;
        canvas.StrokeColor = p >= 0.999f ? Cumplida : Agua;
        if (p >= 0.999f)
            canvas.DrawEllipse(x, y, lado, lado);
        else
            canvas.DrawArc(x, y, lado, lado, 90, 90 - 360 * p, true, false);
    }
}

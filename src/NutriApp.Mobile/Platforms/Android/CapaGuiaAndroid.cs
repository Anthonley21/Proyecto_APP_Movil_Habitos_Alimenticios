using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
// Alias: MAUI también tiene Paint, RectF y Button (usings globales); aquí se usan los de Android
using AColor = Android.Graphics.Color;
using Button = Android.Widget.Button;
using Paint = Android.Graphics.Paint;
using RectF = Android.Graphics.RectF;

namespace NutriApp.Mobile;

/// <summary>
/// ACT-20 · Capa de la guía (estilo «spotlight»). Va encima de TODA la ventana, incluida la barra de pestañas:
/// oscurece todo, deja un hueco claro con contorno blanco sobre lo que se explica (la pestaña completa, con su nombre, o un
/// elemento de la pantalla, en un rectángulo redondeado) y muestra una tarjeta con el texto, «Saltar guía» y «Siguiente».
/// Es una vista nativa de Android para que cubra también la barra de pestañas de Shell; los textos y botones son
/// vistas normales, así que TalkBack los lee.
/// </summary>
public sealed class CapaGuiaAndroid : FrameLayout
{
    private readonly float _dp;
    private readonly Paint _sombra = new(PaintFlags.AntiAlias) { Color = AColor.Argb(200, 0, 0, 0) };
    private readonly Paint _contorno = new(PaintFlags.AntiAlias) { Color = AColor.White };
    private readonly Paint _halo = new(PaintFlags.AntiAlias) { Color = AColor.Argb(90, 255, 255, 255) };
    private readonly LinearLayout _tarjeta;
    private readonly TextView _contador, _titulo, _texto;
    private readonly Button _saltar, _siguiente;
    private RectF? _hueco;
    private bool _circulo;
    // ACT-22: el hueco se desliza de un elemento al siguiente en vez de saltar
    private RectF? _huecoAnterior;
    private float _avance = 1f;
    private Android.Animation.ValueAnimator? _animacion;

    public CapaGuiaAndroid(Context contexto, Action alSaltar, Action alSiguiente) : base(contexto)
    {
        _dp = contexto.Resources!.DisplayMetrics!.Density;
        SetWillNotDraw(false);
        Clickable = true;   // nada de lo de atrás se puede tocar mientras está la guía
        Focusable = true;
        ImportantForAccessibility = ImportantForAccessibility.No;

        _contorno.SetStyle(Paint.Style.Stroke);
        _contorno.StrokeWidth = 3 * _dp;
        _halo.SetStyle(Paint.Style.Stroke);
        _halo.StrokeWidth = 10 * _dp;

        _tarjeta = new LinearLayout(contexto) { Orientation = Orientation.Vertical };
        _tarjeta.SetPadding(Dp(20), Dp(18), Dp(20), Dp(14));
        _tarjeta.Background = Redondeado(AColor.White, 20);
        _tarjeta.Elevation = 8 * _dp;
        _tarjeta.ImportantForAccessibility = ImportantForAccessibility.Yes;
        _tarjeta.Visibility = ViewStates.Invisible;   // hasta que se mide el primer paso

        _contador = Texto(contexto, 13, AColor.ParseColor("#5A635A"), false);
        _titulo = Texto(contexto, 20, AColor.ParseColor("#1C211C"), true);
        _titulo.SetPadding(0, Dp(2), 0, Dp(6));
        _texto = Texto(contexto, 15, AColor.ParseColor("#3D453D"), false);
        _texto.SetLineSpacing(0, 1.15f);

        var botones = new LinearLayout(contexto) { Orientation = Orientation.Horizontal };
        botones.SetGravity(GravityFlags.CenterVertical);
        botones.SetPadding(0, Dp(14), 0, 0);

        _saltar = new Button(contexto) { Text = "Saltar guía" };
        _saltar.SetAllCaps(false);
        _saltar.SetTextColor(AColor.ParseColor("#1F4A29"));
        _saltar.SetTextSize(Android.Util.ComplexUnitType.Sp, 15);
        _saltar.Background = null;
        _saltar.BackgroundTintList = null;
        _saltar.StateListAnimator = null;
        _saltar.SetMinHeight(Dp(48));
        _saltar.Click += (_, _) => alSaltar();

        _siguiente = new Button(contexto) { Text = "Siguiente" };
        _siguiente.SetAllCaps(false);
        _siguiente.SetTextColor(AColor.White);
        _siguiente.SetTextSize(Android.Util.ComplexUnitType.Sp, 16);
        _siguiente.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        _siguiente.Background = Redondeado(AColor.ParseColor("#2E6B3C"), 12);
        _siguiente.BackgroundTintList = null;
        _siguiente.StateListAnimator = null;
        _siguiente.SetMinHeight(Dp(48));
        _siguiente.SetPadding(Dp(24), 0, Dp(24), 0);
        _siguiente.Click += (_, _) => alSiguiente();

        botones.AddView(_saltar, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        botones.AddView(_siguiente, new LinearLayout.LayoutParams(0, Dp(48), 1) { LeftMargin = Dp(10) });

        _tarjeta.AddView(_contador);
        _tarjeta.AddView(_titulo);
        _tarjeta.AddView(_texto);
        _tarjeta.AddView(botones);
        AddView(_tarjeta, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
    }

    /// <summary>Se llama cuando la ventana cambia de tamaño (por ejemplo, al girar el celular).</summary>
    public Action? AlCambiarTamano { get; set; }

    /// <summary>Muestra un paso. <paramref name="hueco"/> en píxeles de la ventana, o null para no iluminar nada.</summary>
    public void Mostrar(string contador, string titulo, string texto, string textoSiguiente, bool mostrarSaltar,
        RectF? hueco, bool circulo)
    {
        _contador.Text = contador;
        _titulo.Text = titulo;
        _texto.Text = texto;
        _siguiente.Text = textoSiguiente;
        _saltar.Visibility = mostrarSaltar ? ViewStates.Visible : ViewStates.Invisible;
        _tarjeta.ContentDescription = $"{contador}. {titulo}. {texto}";
        _huecoAnterior = HuecoActual();
        _hueco = hueco;
        _circulo = circulo;
        UbicarTarjeta();
        _tarjeta.Visibility = ViewStates.Visible;

        // ACT-22: la tarjeta aparece con un fundido subiendo un poco; el hueco se desliza a su nuevo lugar
        _tarjeta.Alpha = 0f;
        _tarjeta.TranslationY = 16 * _dp;
        _tarjeta.Animate()!.Alpha(1f)!.TranslationY(0f)!.SetDuration(260)!
            .SetInterpolator(new Android.Views.Animations.DecelerateInterpolator())!.Start();
        _animacion?.Cancel();
        if (_huecoAnterior is not null && _hueco is not null)
        {
            _avance = 0f;
            _animacion = Android.Animation.ValueAnimator.OfFloat(0f, 1f)!;
            _animacion.SetDuration(320);
            _animacion.SetInterpolator(new Android.Views.Animations.DecelerateInterpolator());
            _animacion.Update += (_, e) => { _avance = e.Animation.AnimatedFraction; Invalidate(); };
            _animacion.Start();
        }
        else
        {
            _avance = 1f;
        }
        Invalidate();
        _tarjeta.SendAccessibilityEvent(Android.Views.Accessibility.EventTypes.ViewFocused);
    }

    /// <summary>La tarjeta va debajo del hueco si cabe; si no, encima. Sin hueco, centrada.</summary>
    private void UbicarTarjeta()
    {
        if (Width == 0 || Height == 0)
        {
            Post(UbicarTarjeta);
            return;
        }
        var margen = Dp(16);
        var ancho = Math.Min(Width - 2 * margen, Dp(560));
        _tarjeta.Measure(MeasureSpec.MakeMeasureSpec(ancho, MeasureSpecMode.Exactly),
            MeasureSpec.MakeMeasureSpec(Height, MeasureSpecMode.AtMost));
        var alto = _tarjeta.MeasuredHeight;
        var arriba = Dp(40);              // bajo la barra de estado
        var abajo = Height - Dp(24);

        int y;
        if (_hueco is not { } h)
            y = (Height - alto) / 2;
        else if (h.Bottom + Dp(16) + alto <= abajo)
            y = (int)h.Bottom + Dp(16);
        else if (h.Top - Dp(16) - alto >= arriba)
            y = (int)h.Top - Dp(16) - alto;
        else
            y = Math.Max(arriba, abajo - alto);   // el hueco es muy alto: la tarjeta abajo, encima del hueco

        var lp = new LayoutParams(ancho, ViewGroup.LayoutParams.WrapContent)
        {
            Gravity = GravityFlags.Top | GravityFlags.CenterHorizontal,
            TopMargin = Math.Clamp(y, arriba, Math.Max(arriba, abajo - alto)),
        };
        _tarjeta.LayoutParameters = lp;
    }

    /// <summary>El hueco tal como se ve ahora (a mitad del deslizamiento, si lo hay).</summary>
    private RectF? HuecoActual()
    {
        if (_hueco is not { } fin)
            return null;
        if (_huecoAnterior is not { } ini || _avance >= 1f)
            return fin;
        float t = _avance;
        return new RectF(ini.Left + (fin.Left - ini.Left) * t, ini.Top + (fin.Top - ini.Top) * t,
            ini.Right + (fin.Right - ini.Right) * t, ini.Bottom + (fin.Bottom - ini.Bottom) * t);
    }

    protected override void DispatchDraw(Canvas canvas)
    {
        var hueco = HuecoActual();
        // Todo oscuro menos el hueco (regla par-impar: el hueco queda sin pintar)
        using var camino = new Android.Graphics.Path();
        camino.SetFillType(Android.Graphics.Path.FillType.EvenOdd!);
        camino.AddRect(0, 0, Width, Height, Android.Graphics.Path.Direction.Cw!);
        if (hueco is { } h)
        {
            if (_circulo)
                camino.AddCircle(h.CenterX(), h.CenterY(), Radio(h), Android.Graphics.Path.Direction.Cw!);
            else
                camino.AddRoundRect(h, 16 * _dp, 16 * _dp, Android.Graphics.Path.Direction.Cw!);
        }
        canvas.DrawPath(camino, _sombra);

        if (hueco is { } r)
        {
            if (_circulo)
            {
                canvas.DrawCircle(r.CenterX(), r.CenterY(), Radio(r) + 5 * _dp, _halo);
                canvas.DrawCircle(r.CenterX(), r.CenterY(), Radio(r), _contorno);
            }
            else
            {
                var fuera = new RectF(r.Left - 5 * _dp, r.Top - 5 * _dp, r.Right + 5 * _dp, r.Bottom + 5 * _dp);
                canvas.DrawRoundRect(fuera, 20 * _dp, 20 * _dp, _halo);
                canvas.DrawRoundRect(r, 16 * _dp, 16 * _dp, _contorno);
            }
        }
        base.DispatchDraw(canvas);
    }

    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        if (oldw != 0 && (w != oldw || h != oldh))
            AlCambiarTamano?.Invoke();
    }

    private static float Radio(RectF h) => Math.Max(h.Width(), h.Height()) / 2f;

    private int Dp(int valor) => (int)(valor * _dp + 0.5f);

    private GradientDrawable Redondeado(AColor color, int radioDp)
    {
        var d = new GradientDrawable();
        d.SetColor(color);
        d.SetCornerRadius(radioDp * _dp);
        return d;
    }

    private static TextView Texto(Context contexto, float sp, AColor color, bool negrita)
    {
        var t = new TextView(contexto);
        t.SetTextSize(Android.Util.ComplexUnitType.Sp, sp);
        t.SetTextColor(color);
        if (negrita)
            t.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        return t;
    }
}

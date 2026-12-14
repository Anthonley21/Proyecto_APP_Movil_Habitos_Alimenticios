using System.ComponentModel;
using NutriApp.Mobile.Core.ViewModels;
#if ANDROID
using Google.Android.Material.BottomNavigation;
using ARectF = Android.Graphics.RectF;
using AView = Android.Views.View;
using AViewGroup = Android.Views.ViewGroup;
#endif

namespace NutriApp.Mobile.Servicios;

/// <summary>
/// ACT-20 · Pone en pantalla la guía de la primera vez (<see cref="GuiaViewModel"/>): en Android, una capa encima de
/// toda la ventana que oscurece todo y deja iluminado lo que se explica (<c>CapaGuiaAndroid</c>). Busca qué iluminar
/// en la pantalla actual (un elemento por su x:Name o la pestaña de abajo) cada vez que cambia el paso, aparece
/// una pestaña o se gira el celular. En otras plataformas no muestra nada (la app se usa en Android).
/// </summary>
public sealed class GuiaEnPantalla
{
    /// <summary>Espera para que la pantalla de atrás termine de dibujarse antes de medir.</summary>
    private static readonly TimeSpan Espera = TimeSpan.FromMilliseconds(350);

    private readonly GuiaViewModel _guia;
#if ANDROID
    private int _version;
    private CapaGuiaAndroid? _capa;
#endif

    public GuiaEnPantalla(GuiaViewModel guia)
    {
        _guia = guia;
        _guia.PropertyChanged += AlCambiarGuia;
    }

    private void AlCambiarGuia(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GuiaViewModel.Activa) or nameof(GuiaViewModel.Indice))
            Refrescar();
    }

    /// <summary>Vuelve a dibujar el paso actual (también lo llama cada pestaña al aparecer).</summary>
    public void Refrescar() => MainThread.BeginInvokeOnMainThread(async () =>
    {
        try
        {
            await RefrescarAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudo mostrar la guía: {ex}");
        }
    });

    private async Task RefrescarAsync()
    {
#if ANDROID
        var version = ++_version;
        if (!_guia.Activa)
        {
            Quitar();
            return;
        }
        if (Asegurar() is not { } capa)
            return;
        // Espera a que la pantalla termine de dibujarse. Las opciones se cargan de la API, así que si lo que hay que
        // iluminar todavía no aparece, vuelve a intentar unas veces (hasta unos 4 s) antes de mostrar sin hueco.
        (ARectF? Hueco, bool Circulo) medida = (null, false);
        for (var intento = 0; intento < 12; intento++)
        {
            await Task.Delay(Espera);
            if (version != _version || !_guia.Activa)
                return;   // mientras esperaba cambió el paso: lo dibuja la llamada más nueva
            medida = Medir();
            if (medida.Hueco is not null || _guia.Foco.Length == 0)
                break;
        }
        var (hueco, circulo) = medida;
        capa.Mostrar(_guia.Contador, _guia.Titulo, _guia.Texto, _guia.TextoSiguiente, _guia.NoEsUltimo, hueco, circulo);
#else
        await Task.CompletedTask;
#endif
    }

#if ANDROID
    private static AViewGroup? Raiz() =>
        Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window?.DecorView as AViewGroup;

    /// <summary>Agrega la capa encima de todo (una sola vez por apertura de la guía).</summary>
    private CapaGuiaAndroid? Asegurar()
    {
        if (Raiz() is not { } raiz)
            return null;
        if (_capa is null || !ReferenceEquals(_capa.Context, raiz.Context))
        {
            _capa = new CapaGuiaAndroid(raiz.Context!,
                alSaltar: () => _guia.SaltarComando.Execute(null),
                alSiguiente: () => _guia.SiguienteComando.Execute(null))
            {
                AlCambiarTamano = Refrescar,
            };
        }
        if (_capa.Parent is null)
        {
            raiz.AddView(_capa, new AViewGroup.LayoutParams(AViewGroup.LayoutParams.MatchParent, AViewGroup.LayoutParams.MatchParent));
            _capa.Elevation = 100f;
            // ACT-22: la pantalla se oscurece de a poco
            _capa.Alpha = 0f;
            _capa.Animate()!.Alpha(1f)!.SetDuration(250)!.Start();
        }
        else if (_capa.Alpha < 1f)
        {
            // Se estaba desvaneciendo (la guía se cerró y se volvió a abrir enseguida): se queda visible
            _capa.Animate()!.Cancel();
            _capa.Alpha = 1f;
        }
        _capa.BringToFront();
        return _capa;
    }

    /// <summary>ACT-22 · La capa se desvanece y luego se quita.</summary>
    private void Quitar()
    {
        if (_capa is not { Parent: not null } capa)
            return;
        capa.Animate()!.Alpha(0f)!.SetDuration(200)!.WithEndAction(new Java.Lang.Runnable(() =>
        {
            if (capa.Parent is AViewGroup p && !_guia.Activa)
                p.RemoveView(capa);
            capa.Alpha = 1f;
        }))!.Start();
    }

    /// <summary>
    /// Qué iluminar, en píxeles de la ventana: la celda de la pestaña (ícono y nombre) o el elemento con ese x:Name en la
    /// pantalla actual (rectángulo con un margen). Si es una lista (BindableLayout), su primer elemento.
    /// </summary>
    private (ARectF? Hueco, bool Circulo) Medir()
    {
        var raiz = Raiz();
        if (raiz is null)
            return (null, false);
        var dp = raiz.Context!.Resources!.DisplayMetrics!.Density;
        var foco = _guia.Foco;
        var pos = new int[2];

        if (foco == GuiaViewModel.FocoPestana)
        {
            if (Buscar<BottomNavigationView>(raiz) is not { } barra)
                return (null, false);
            ARectF celda;
            if (barra.ChildCount > 0 && barra.GetChildAt(0) is AViewGroup menu && menu.ChildCount > _guia.Pestana
                && menu.GetChildAt(_guia.Pestana) is { } item)
            {
                item.GetLocationInWindow(pos);
                celda = new ARectF(pos[0], pos[1], pos[0] + item.Width, pos[1] + item.Height);
            }
            else
            {
                barra.GetLocationInWindow(pos);
                var ancho = barra.Width / 5f;
                celda = new ARectF(pos[0] + ancho * _guia.Pestana, pos[1],
                    pos[0] + ancho * (_guia.Pestana + 1), pos[1] + barra.Height - barra.PaddingBottom);
            }
            // Toda la celda de la pestaña (ícono y nombre): un círculo cortaba nombres largos como «Progreso»
            var borde = 2 * dp;
            return (new ARectF(celda.Left + borde, celda.Top + borde, celda.Right - borde, celda.Bottom - borde), false);
        }

        if (foco.Length == 0 || Shell.Current?.CurrentPage is not { } pagina)
            return (null, false);
        // "Lista>Clase": en el primer elemento de la lista, el que tiene ese ClassId (por ejemplo, el botón «Elegir»)
        var partes = foco.Split('>');
        var elemento = pagina.FindByName<VisualElement>(partes[0]);
        if (elemento is Layout lista && BindableLayout.GetItemsSource(lista) is not null
            && lista.Children.Count > 0 && lista.Children[0] is VisualElement primero)
            elemento = primero;
        if (partes.Length > 1 && elemento is not null)
            elemento = BuscarClase(elemento, partes[1]) as VisualElement;
        if (elemento?.Handler?.PlatformView is not AView vista || vista.Width == 0 || !elemento.IsVisible)
            return (null, false);

        vista.GetLocationInWindow(pos);
        var margen = 8 * dp;
        var hueco = new ARectF(pos[0] - margen, pos[1] - margen, pos[0] + vista.Width + margen, pos[1] + vista.Height + margen);
        // Que no tape la barra de pestañas
        if (Buscar<BottomNavigationView>(raiz) is { } abajo)
        {
            abajo.GetLocationInWindow(pos);
            hueco.Bottom = Math.Min(hueco.Bottom, pos[1] - 4 * dp);
        }
        return hueco.Height() > 24 * dp ? (hueco, false) : (null, false);
    }

    private static Element? BuscarClase(Element elemento, string clase)
    {
        if (elemento.ClassId == clase)
            return elemento;
        if (elemento is IVisualTreeElement arbol)
        {
            foreach (var hijo in arbol.GetVisualChildren())
            {
                if (hijo is Element e && BuscarClase(e, clase) is { } encontrado)
                    return encontrado;
            }
        }
        return null;
    }

    private static T? Buscar<T>(AView vista) where T : AView
    {
        if (vista is T encontrada && vista.Visibility == Android.Views.ViewStates.Visible)
            return encontrada;
        if (vista is AViewGroup grupo)
        {
            for (var i = 0; i < grupo.ChildCount; i++)
            {
                if (grupo.GetChildAt(i) is { } hijo && Buscar<T>(hijo) is { } r)
                    return r;
            }
        }
        return null;
    }
#endif
}

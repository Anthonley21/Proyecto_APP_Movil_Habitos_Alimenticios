namespace NutriApp.Mobile.Core.Navegacion;

/// <summary>Navegación entre pantallas. En la app la implementa Shell (GoToAsync); en las pruebas, un registro.</summary>
public interface INavegacion
{
    Task IrAAsync(string ruta, IDictionary<string, object>? parametros = null);
}

/// <summary>Rutas de Shell (AppShell.xaml y Routing.RegisterRoute en AppShell.xaml.cs).</summary>
public static class Rutas
{
    /// <summary>Pantalla inicial sin sesión (raíz).</summary>
    public const string Bienvenida = "//bienvenida";
    /// <summary>Raíz con sesión iniciada: las pestañas Hoy (menú del día, ACT-15) y Perfil.</summary>
    public const string Inicio = "//inicio";
    /// <summary>Páginas que se apilan encima (registradas con Routing.RegisterRoute).</summary>
    public const string Registro = "registro";
    public const string Login = "login";
    public const string Perfil = "perfil";
    /// <summary>ACT-15 · Las alternativas de una comida (con el parámetro <see cref="ParamComida"/>).</summary>
    public const string Comida = "comida";
    /// <summary>ACT-19.1 · Pestaña Registrar abierta en «Peso» (desde Progreso).</summary>
    public const string RegistrarPeso = "//inicio/registrar";
    /// <summary>ACT-20 · Ayuda de cada pantalla (se abre desde Perfil).</summary>
    public const string Ayuda = "ayuda";
    /// <summary>ACT-20 · Las 5 pestañas (la guía de la primera vez las recorre).</summary>
    public const string PestanaHoy = "//inicio/hoy";
    public const string PestanaRegistrar = "//inicio/registrar";
    public const string PestanaAgua = "//inicio/agua";
    public const string PestanaProgreso = "//inicio/progreso";
    public const string PestanaPerfil = "//inicio/miperfil";
    /// <summary>Vuelve una pantalla atrás.</summary>
    public const string Atras = "..";

    /// <summary>Inicio de sesión desde cero (por ejemplo, cuando venció el token).</summary>
    public const string LoginDesdeCero = Bienvenida + "/" + Login;

    // Parámetros
    public const string ParamCuentaCreada = "creada";
    public const string ParamCorreo = "correo";
    public const string ParamSesionVencida = "vencida";
    public const string ParamModo = "modo";
    public const string ModoEditar = "editar";
    public const string ParamComida = "comida";
    /// <summary>ACT-20 · Al volver a Hoy después de «Elegir»: el mensaje de lo que quedó registrado.</summary>
    public const string ParamElegida = "elegida";
}

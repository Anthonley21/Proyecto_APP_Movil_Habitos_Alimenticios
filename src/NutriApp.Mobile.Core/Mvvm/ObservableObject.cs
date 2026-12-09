using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace NutriApp.Mobile.Core.Mvvm;

/// <summary>Base de los ViewModels: avisa a la pantalla cuando cambia una propiedad (INotifyPropertyChanged).</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Cambia el campo y avisa solo si el valor es distinto. Devuelve true si cambió.</summary>
    protected bool SetProperty<T>(ref T campo, T valor, [CallerMemberName] string? propiedad = null)
    {
        if (EqualityComparer<T>.Default.Equals(campo, valor))
            return false;
        campo = valor;
        OnPropertyChanged(propiedad);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propiedad = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propiedad));

    /// <summary>Avisa de varias propiedades calculadas a la vez.</summary>
    protected void OnPropertiesChanged(params string[] propiedades)
    {
        foreach (var p in propiedades)
            OnPropertyChanged(p);
    }
}

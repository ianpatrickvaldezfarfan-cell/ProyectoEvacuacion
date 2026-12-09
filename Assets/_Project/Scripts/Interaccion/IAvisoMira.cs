namespace FICCT.Interaccion
{
    /// <summary>
    /// Algo que muestra un aviso en pantalla al apuntarle con la mira (sin acción con E),
    /// p. ej. "Fuego demasiado grande: ¡evacúa!". Puede estar en el colisor o en un padre.
    /// </summary>
    public interface IAvisoMira
    {
        /// <summary>Texto del aviso; null o vacío = nada que mostrar.</summary>
        string TextoAviso { get; }
    }
}

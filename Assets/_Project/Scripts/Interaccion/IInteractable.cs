using UnityEngine;

namespace FICCT.Interaccion
{
    /// <summary>
    /// Algo con lo que el jugador puede interactuar con la tecla E apuntándole con la mira.
    /// El componente puede estar en el objeto del colisor o en cualquiera de sus padres.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Texto de la acción que se muestra como "E - {TextoInteraccion}".</summary>
        string TextoInteraccion { get; }
        bool PuedeInteractuar { get; }
        void Interactuar(GameObject quien);
    }
}

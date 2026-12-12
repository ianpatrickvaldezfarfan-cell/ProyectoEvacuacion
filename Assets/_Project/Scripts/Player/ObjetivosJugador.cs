using System.Collections.Generic;
using FICCT.Core;
using FICCT.Emergencia;

namespace FICCT.Jugador
{
    /// <summary>
    /// Objetivo actual del jugador y lista de tareas para el HUD. Se calcula a partir del estado del simulacro
    /// (sin estado propio): lo usa HUDJugador cada frame y las pruebas.
    /// </summary>
    public static class ObjetivosJugador
    {
        public struct Tarea
        {
            public string Texto;
            public bool Hecha;
            public Tarea(string texto, bool hecha) { Texto = texto; Hecha = hecha; }
        }

        /// <summary>Objetivo principal (una frase) o null si el simulacro terminó.</summary>
        public static string Principal(GameManager gm, ExtintorJugador ext, GestorHumo humo)
        {
            if (gm == null) return null;
            switch (gm.Estado)
            {
                case EstadoSimulacro.Normal:
                    return "Clase en curso: cuando suene la alarma, evacúa";
                case EstadoSimulacro.Emergencia:
                    if (humo != null && humo.ExposicionJugador > 0.15f) return "¡Sal del humo! Agáchate (C) y busca aire limpio";
                    if (gm.EsperandoConteo) return "Espera en el punto de encuentro a los que vienen";
                    if (gm.EscoltasEnCamino > 0) return "Lleva a quienes te siguen al punto de encuentro";
                    if (gm.HayDecano && !gm.DecanoRescatado)
                        return gm.Salvadas >= gm.SalvadasRequeridas
                            ? $"Rescata al Decano ({gm.PisoDecano}) o evacúa al punto de encuentro"
                            : $"Rescata al Decano ({gm.PisoDecano})";
                    if (gm.Salvadas < gm.SalvadasRequeridas) return $"Rescata a las personas atrapadas ({gm.Salvadas}/{gm.TotalAtrapadas})";
                    return "Evacúa al punto de encuentro";
                default:
                    return null;
            }
        }

        /// <summary>Tareas del simulacro con su estado (vacía si terminó).</summary>
        public static List<Tarea> Tareas(GameManager gm, ExtintorJugador ext)
        {
            var l = new List<Tarea>();
            if (gm == null || gm.Estado == EstadoSimulacro.Finalizado) return l;
            if (gm.Estado == EstadoSimulacro.Normal)
            {
                l.Add(new Tarea("Opcional: activa la alarma en un pulsador rojo (E)", gm.AlarmaActivadaPorJugador));
                return l;
            }
            if (gm.HayDecano)
                l.Add(new Tarea($"Rescata al Decano en su oficina ({gm.PisoDecano}) · {gm.puntosDecano} pts", gm.DecanoRescatado));
            if (gm.TotalPersonalOficina > 0)
                l.Add(new Tarea($"Ayuda al personal de las oficinas ({gm.PersonalOficinaRescatado}/{gm.TotalPersonalOficina}) · {gm.puntosPersonalOficina} pts c/u",
                    gm.PersonalOficinaRescatado >= gm.TotalPersonalOficina));
            l.Add(new Tarea($"Rescata a las personas atrapadas ({gm.Salvadas}/{gm.TotalAtrapadas}, mínimo {gm.SalvadasRequeridas})",
                gm.Salvadas >= gm.SalvadasRequeridas));
            if (gm.TotalDesorientados > 0)
                l.Add(new Tarea($"Guía a la persona desorientada ({gm.DesorientadosGuiados}/{gm.TotalDesorientados})",
                    gm.DesorientadosGuiados >= gm.TotalDesorientados));
            if (ext == null || !ext.Tiene) l.Add(new Tarea("Recoge un extintor", false));
            else l.Add(new Tarea($"Apaga los fuegos pequeños ({gm.FuegosApagados} apagados)", gm.FuegosApagados > 0));
            l.Add(new Tarea($"Cierra puertas para frenar el humo ({gm.PuertasCerradasHumo})", gm.PuertasCerradasHumo > 0));
            l.Add(new Tarea("Llega al punto de encuentro", gm.JugadorEnZona()));
            return l;
        }
    }
}

using System.Text;

namespace HospitalVR.RCP
{
    public enum RcpVerdict { SinDatos, AMejorar, Casi, MuyBien }

    /// <summary>
    /// Valoración amable de cada métrica y textos de resultados. Es solo orientación para practicar:
    /// no mide fuerza ni profundidad y no es una evaluación clínica.
    /// </summary>
    public static class RcpFeedback
    {
        public const string Good = "#5EE6A8", Almost = "#F7C25B", Improve = "#FF8A8A", Muted = "#9FB3C8", Accent = "#2EC4B6";
        public const string NoData = "Datos insuficientes";

        public static RcpVerdict RateVerdict(float meanRate)
        {
            if (meanRate <= 0f) return RcpVerdict.SinDatos;
            if (meanRate >= 100f && meanRate <= 120f) return RcpVerdict.MuyBien;
            return meanRate >= 90f && meanRate <= 130f ? RcpVerdict.Casi : RcpVerdict.AMejorar;
        }

        /// <summary>Proporción de compresiones o retornos correctos: 80 % o más es muy bien.</summary>
        public static RcpVerdict ShareVerdict(int good, int total)
        {
            if (total <= 0) return RcpVerdict.SinDatos;
            float share = (float)good / total;
            return share >= .8f ? RcpVerdict.MuyBien : share >= .6f ? RcpVerdict.Casi : RcpVerdict.AMejorar;
        }

        public static RcpVerdict PauseVerdict(float longestPause, int compressions)
        {
            if (compressions <= 0) return RcpVerdict.SinDatos;
            return longestPause <= 4f ? RcpVerdict.MuyBien : longestPause <= 10f ? RcpVerdict.Casi : RcpVerdict.AMejorar;
        }

        public static RcpVerdict HandsVerdict(float handsOffTime, int compressions)
        {
            if (compressions <= 0) return RcpVerdict.SinDatos;
            return handsOffTime <= 2f ? RcpVerdict.MuyBien : handsOffTime <= 6f ? RcpVerdict.Casi : RcpVerdict.AMejorar;
        }

        public static string Label(RcpVerdict verdict)
        {
            switch (verdict)
            {
                case RcpVerdict.MuyBien: return "¡Muy bien!";
                case RcpVerdict.Casi: return "Casi";
                case RcpVerdict.AMejorar: return "A mejorar";
                default: return "";
            }
        }

        public static string Colored(RcpVerdict verdict)
        {
            switch (verdict)
            {
                case RcpVerdict.MuyBien: return "<color=" + Good + "><b>" + Label(verdict) + "</b></color>";
                case RcpVerdict.Casi: return "<color=" + Almost + "><b>" + Label(verdict) + "</b></color>";
                case RcpVerdict.AMejorar: return "<color=" + Improve + "><b>" + Label(verdict) + "</b></color>";
                default: return "";
            }
        }

        public static string RateText(RcpResults r) => r.meanRate > 0f ? r.meanRate.ToString("0") + " por minuto" : NoData;
        public static string ShareText(int good, int total) => total > 0 ? (100f * good / total).ToString("0") + " %" : NoData;

        static string Muted_(string text) => "<color=" + Muted + ">" + text + "</color>";
        static string Warn(string text) => "<color=" + Almost + ">" + text + "</color>";

        /// <summary>Resultados en columnas para la pantalla de la estación (texto ancho).</summary>
        public static string PanelReport(RcpResults r)
        {
            var sb = new StringBuilder();
            sb.Append(Muted_("Tiempo")).Append("  <b>").Append(r.duration.ToString("0")).Append(" s</b>    ")
              .Append(Muted_("Compresiones")).Append("  <b>").Append(r.compressions).Append("</b>\n");
            Row(sb, "Ritmo", r.meanRate > 0f ? r.meanRate.ToString("0") + " por min" : null, RateVerdict(r.meanRate));
            Row(sb, "En el ritmo ideal", r.ratedCompressions > 0 ? ShareText(r.inTargetRate, r.ratedCompressions) : null, ShareVerdict(r.inTargetRate, r.ratedCompressions));
            Row(sb, "¿Dejaste subir el pecho?", r.evaluatedReturns > 0 ? ShareText(r.fullReturns, r.evaluatedReturns) : null, ShareVerdict(r.fullReturns, r.evaluatedReturns));
            Row(sb, "Pausa más larga", r.compressions > 0 ? r.longestPause.ToString("0.0") + " s" : null, PauseVerdict(r.longestPause, r.compressions));
            if (r.handsOffTime > .5f)
                Row(sb, "Manos fuera de su sitio", r.handsOffTime.ToString("0.0") + " s", HandsVerdict(r.handsOffTime, r.compressions));
            if (r.trackingInterruptions > 0)
                sb.Append(Warn("Los sensores perdieron tus manos " + r.trackingLostTime.ToString("0.0") + " s (" + r.trackingInterruptions + (r.trackingInterruptions == 1 ? " vez)" : " veces)"))).Append('\n');
            sb.Append(Muted_((r.challenge ? "Reto" : "Práctica") + (r.aidsUsed ? " con ayudas" : " sin ayudas")));
            if (!string.IsNullOrEmpty(r.stopReason)) sb.Append("\n").Append(Warn("Intento interrumpido: " + r.stopReason));
            return sb.ToString();
        }

        static void Row(StringBuilder sb, string label, string value, RcpVerdict verdict)
        {
            sb.Append(Muted_(label)).Append("<pos=49%>");
            if (value == null) sb.Append(Muted_(NoData));
            else sb.Append("<b>").Append(value).Append("</b><pos=76%>").Append(Colored(verdict));
            sb.Append('\n');
        }

        /// <summary>Resultados compactos para las tarjetas del menú (texto estrecho).</summary>
        public static string CompactReport(RcpResults r)
        {
            var sb = new StringBuilder();
            sb.Append(string.IsNullOrEmpty(r.stopReason) ? "<b>Intento terminado</b>" : Warn("<b>Interrumpido:</b> " + r.stopReason)).Append('\n');
            sb.Append(Muted_("Tiempo ")).Append(r.duration.ToString("0")).Append(" s   ").Append(Muted_("Compresiones ")).Append(r.compressions).Append('\n');
            Compact(sb, "Ritmo", r.meanRate > 0f ? r.meanRate.ToString("0") + "/min" : null, RateVerdict(r.meanRate));
            Compact(sb, "En el ritmo ideal", r.ratedCompressions > 0 ? ShareText(r.inTargetRate, r.ratedCompressions) : null, ShareVerdict(r.inTargetRate, r.ratedCompressions));
            Compact(sb, "¿Subió el pecho?", r.evaluatedReturns > 0 ? ShareText(r.fullReturns, r.evaluatedReturns) : null, ShareVerdict(r.fullReturns, r.evaluatedReturns));
            Compact(sb, "Pausa mayor", r.compressions > 0 ? r.longestPause.ToString("0.0") + " s" : null, PauseVerdict(r.longestPause, r.compressions));
            if (r.trackingInterruptions > 0) sb.Append(Warn("Sensores sin ver tus manos " + r.trackingLostTime.ToString("0.0") + " s")).Append('\n');
            sb.Append(Muted_("Ayudas ")).Append(r.aidsUsed ? "sí" : "no");
            return sb.ToString();
        }

        static void Compact(StringBuilder sb, string label, string value, RcpVerdict verdict)
        {
            sb.Append(Muted_(label)).Append(' ');
            if (value == null) sb.Append(Muted_(NoData));
            else sb.Append("<b>").Append(value).Append("</b>  ").Append(Colored(verdict));
            sb.Append('\n');
        }

        public const string ClosureMessage = "¡Llegó la ambulancia! Tu ayuda le dio más posibilidades. Lo hiciste bien.";

        /// <summary>
        /// Cierre del caso: solo cuando una práctica (no el reto) termina con normalidad y hubo compresiones.
        /// Un intento interrumpido o cancelado no cuenta como caso terminado.
        /// </summary>
        public static bool ShowsClosure(RcpResults r) => !r.challenge && string.IsNullOrEmpty(r.stopReason) && r.compressions > 0;

        /// <summary>Consejo final de la práctica en una frase.</summary>
        public static string Advice(RcpResults r)
        {
            if (r.trackingInterruptions > 0) return "Los sensores perdieron tus manos. Mantén los mandos a la vista y repite.";
            if (r.compressions == 0) return "No se notó ninguna compresión. Toca REINICIAR para intentarlo otra vez.";
            if (r.meanRate <= 0f) return NoData + ": haz varias compresiones seguidas con el metrónomo.";
            if (r.longestPause > 10f) return "Hubo pausas largas. Intenta no parar entre compresiones.";
            if (r.meanRate < 100f) return "Fuiste despacio. Sigue el metrónomo (110 por minuto) y repite.";
            if (r.meanRate > 120f) return "Fuiste muy rápido. Baja un poco el ritmo y repite.";
            if (r.evaluatedReturns > 0 && r.fullReturns < r.evaluatedReturns * .8f) return "Deja que las manos suban del todo antes de la siguiente compresión.";
            return "¡Buen trabajo! Repite para mantener el ritmo y dejar subir el pecho.";
        }
    }
}

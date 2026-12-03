using UnityEngine;

namespace HospitalVR.RCP
{
    /// <summary>
    /// Lógica pura del aviso "Empuja un poco más hondo". Guarda el recorrido del mando de las últimas
    /// compresiones y se activa si la mediana queda por debajo del umbral. Se apaga con un pequeño margen
    /// (histéresis) para que el mensaje no parpadee. No forma parte de los resultados ni de las valoraciones.
    /// El recorrido es el del mando, no la profundidad real del tórax.
    /// </summary>
    public sealed class RcpPushHint
    {
        /// <summary>
        /// El detector solo cuenta ciclos con al menos 3,5 cm de descenso, así que el umbral debe quedar un poco
        /// por encima para poder activarse.
        /// </summary>
        public const float DefaultThreshold = .045f;
        public const int DefaultWindow = 5;

        readonly float[] samples;
        readonly float threshold, hysteresis;
        readonly int minSamples;
        int count, next;

        public RcpPushHint(int window = DefaultWindow, float threshold = DefaultThreshold, float hysteresis = .004f, int minSamples = 3)
        {
            samples = new float[Mathf.Max(1, window)];
            this.threshold = threshold;
            this.hysteresis = Mathf.Max(0f, hysteresis);
            this.minSamples = Mathf.Clamp(minSamples, 1, samples.Length);
        }

        public bool Active { get; private set; }
        public int Count => count;

        /// <summary>Mediana de los recorridos guardados (0 si no hay ninguno).</summary>
        public float Median
        {
            get
            {
                if (count == 0) return 0f;
                var copy = new float[count];
                System.Array.Copy(samples, copy, count);
                System.Array.Sort(copy);
                int mid = count / 2;
                return count % 2 == 1 ? copy[mid] : (copy[mid - 1] + copy[mid]) * .5f;
            }
        }

        public void Add(float travel)
        {
            if (!float.IsFinite(travel) || travel <= 0f) return;
            samples[next] = travel;
            next = (next + 1) % samples.Length;
            if (count < samples.Length) count++;
            if (count < minSamples) { Active = false; return; }

            float median = Median;
            if (!Active && median < threshold) Active = true;
            else if (Active && median >= threshold + hysteresis) Active = false;
        }

        public void Clear()
        {
            count = 0; next = 0; Active = false;
        }
    }
}

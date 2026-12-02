using UnityEngine;

namespace HospitalVR.RCP
{
    /// <summary>
    /// Indicador horizontal de ritmo: una pista con la zona verde (100-120 por minuto) y una aguja
    /// que se desliza suavemente hacia el ritmo actual.
    /// </summary>
    public sealed class RcpRateGauge : MonoBehaviour
    {
        [Tooltip("Ritmo en el extremo izquierdo y derecho de la pista.")]
        public float minRate = 60f, maxRate = 160f;
        [Tooltip("Zona ideal.")]
        public float zoneMin = 100f, zoneMax = 120f;
        [Tooltip("Largo de la pista en metros locales.")]
        public float trackWidth = .88f;
        public Transform needle;
        public SpriteRenderer[] needleParts;
        public Color inZone = new Color(.37f, .90f, .66f), outZone = new Color(.97f, .76f, .36f);
        public float smoothTime = .12f;

        float targetX, velocity;
        bool needleShown;
        Color needleColor = Color.white;

        /// <summary>Posición local en X para un ritmo dado.</summary>
        public float XForRate(float rate) => (Mathf.InverseLerp(minRate, maxRate, rate) - .5f) * trackWidth;

        /// <summary>Mueve la aguja; con ritmo 0 la oculta hasta que haya datos.</summary>
        public void SetRate(float rate)
        {
            bool shown = rate > 0f;
            if (shown)
            {
                float x = XForRate(Mathf.Clamp(rate, minRate, maxRate));
                if (!needleShown && needle) needle.localPosition = new Vector3(x, needle.localPosition.y, needle.localPosition.z);
                targetX = x;
                needleColor = rate >= zoneMin && rate <= zoneMax ? inZone : outZone;
            }
            if (shown == needleShown) { if (shown) ApplyColor(); return; }
            needleShown = shown;
            if (needle) needle.gameObject.SetActive(shown);
            if (shown) ApplyColor();
        }

        void ApplyColor()
        {
            if (needleParts == null) return;
            foreach (var part in needleParts) if (part) part.color = needleColor;
        }

        void OnEnable()
        {
            needleShown = false;
            if (needle) needle.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!needleShown || !needle) return;
            var p = needle.localPosition;
            float x = Mathf.SmoothDamp(p.x, targetX, ref velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            needle.localPosition = new Vector3(x, p.y, p.z);
        }
    }
}

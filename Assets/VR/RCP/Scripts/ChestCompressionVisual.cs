using UnityEngine;

namespace HospitalVR.RCP
{
    /// <summary>
    /// Hace que el pecho del paciente se hunda un poco al comprimir. Desplaza hacia abajo dos huesos de la
    /// columna después de la animación (LateUpdate) y deja en su sitio los huesos del cuello y los hombros,
    /// de modo que solo se hunde el tórax. Es solo un efecto visual: el recorrido del mando no es profundidad
    /// real y la referencia del tórax (RcpChestReference) nunca se mueve.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class ChestCompressionVisual : MonoBehaviour
    {
        [Header("Huesos")]
        public Transform spine1;
        public Transform spine2;
        [Tooltip("Hijos de la columna alta que no deben hundirse (cuello y hombros).")]
        public Transform[] keepInPlace;

        [Header("Origen del movimiento")]
        public RcpCompressionDetector detector;
        public RcpSession session;

        [Header("Ajuste visual")]
        [Tooltip("Hundimiento máximo en metros (unos 4-5 cm).")]
        [Range(.01f, .06f)] public float maxDepth = .045f;
        [Tooltip("Parte del hundimiento que recibe el hueso inferior de la columna. El resto se suma en el superior.")]
        [Range(0f, 1f)] public float lowerShare = .5f;
        public float sinkSpeed = 30f;
        public float riseSpeed = 14f;

        /// <summary>Lo usa el tutorial guiado: mientras está activo manda sobre el detector.</summary>
        [HideInInspector] public bool demoActive;
        [HideInInspector] public float demoDepth;

        public float CurrentDepth { get; private set; }

        Vector3 rest1, rest2;
        Vector3[] restKeep;
        bool captured;

        /// <summary>Hundimiento visual en metros para un recorrido del mando, limitado a "max".</summary>
        public static float VisualDepth(float travel, float max)
        {
            if (!float.IsFinite(travel)) return 0f;
            return Mathf.Clamp(travel, 0f, max);
        }

        /// <summary>Acerca "current" a "target" con una velocidad distinta al bajar y al subir.</summary>
        public static float Follow(float current, float target, float dt, float sinkSpeed, float riseSpeed)
        {
            float speed = target > current ? sinkSpeed : riseSpeed;
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * Mathf.Max(0f, dt)));
        }

        void Capture()
        {
            if (captured || !spine1 || !spine2) return;
            rest1 = spine1.localPosition; rest2 = spine2.localPosition;
            int n = keepInPlace != null ? keepInPlace.Length : 0;
            restKeep = new Vector3[n];
            for (int i = 0; i < n; i++) if (keepInPlace[i]) restKeep[i] = keepInPlace[i].localPosition;
            captured = true;
        }

        void Awake() => Capture();
        void OnDisable() { CurrentDepth = 0f; Apply(0f); }

        float TargetDepth()
        {
            if (demoActive) return VisualDepth(demoDepth, maxDepth);
            if (!detector || !session) return 0f;
            bool practicing = session.State == RcpSessionState.Activa || session.State == RcpSessionState.Preparacion;
            if (!practicing || detector.Status != RcpHandStatus.EnZona) return 0f;
            return VisualDepth(detector.CurrentTravel, maxDepth);
        }

        void LateUpdate()
        {
            Capture();
            if (!captured) return;
            float target = TargetDepth();
            if (target <= 0f && CurrentDepth < .0002f)
            {
                if (CurrentDepth > 0f) { CurrentDepth = 0f; Apply(0f); }
                return;
            }
            CurrentDepth = Follow(CurrentDepth, target, Time.deltaTime, sinkSpeed, riseSpeed);
            Apply(CurrentDepth);
        }

        void Apply(float depth)
        {
            if (!captured) return;
            // Vuelve al reposo (columna, cuello y hombros), anota dónde está cada hueso fijo y luego hunde solo la columna.
            spine1.localPosition = rest1; spine2.localPosition = rest2;
            int n = restKeep.Length;
            for (int i = 0; i < n; i++) if (keepInPlace[i]) keepInPlace[i].localPosition = restKeep[i];
            if (depth <= 0f) return;
            var held = new Vector3[n];
            for (int i = 0; i < n; i++) held[i] = keepInPlace[i] ? keepInPlace[i].position : Vector3.zero;

            spine1.position += Vector3.down * depth * lowerShare;
            spine2.position += Vector3.down * depth * (1f - lowerShare);
            for (int i = 0; i < n; i++) if (keepInPlace[i]) keepInPlace[i].position = held[i];
        }
    }
}

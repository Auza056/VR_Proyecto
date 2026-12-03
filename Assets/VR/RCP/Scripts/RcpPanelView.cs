using TMPro;
using UnityEngine;

namespace HospitalVR.RCP
{
    /// <summary>
    /// Presentación de la práctica: pantalla de mundo, marcador del tórax y botones visibles.
    /// Refresca el texto a una frecuencia fija y solo cambia cadenas cuando cambia la situación.
    /// </summary>
    public sealed class RcpPanelView : MonoBehaviour
    {
        [Header("Modelo")]
        public RcpSession session;
        public RcpCompressionDetector detector;
        public RcpMetronome metronome;
        public bool markerAid = true;
        [Tooltip("El tutorial guiado enciende el marcador aunque no haya práctica en curso.")]
        public bool demoMarker;

        [Header("Pantalla")]
        public TMP_Text stateText;
        public TMP_Text metricsText;
        public TMP_Text hintText;
        public TMP_Text noteText;
        [Min(0.05f)] public float refreshInterval = 0.1f;

        [Header("Pantalla rediseñada (opcional)")]
        [Tooltip("Tres pasos ilustrados mientras no hay práctica.")]
        public GameObject idleGroup;
        [Tooltip("Contador, indicador de ritmo y barra: se ve durante la práctica.")]
        public GameObject liveGroup;
        public GameObject counterGroup;
        public TMP_Text counterText;
        public TMP_Text counterCaption;
        public RcpRateGauge gauge;
        public TMP_Text timeText;
        public SpriteRenderer timeFill;
        public float timeBarWidth = .74f;

        [Header("Consola")]
        public GameObject startButton;
        public GameObject finishButton;
        public GameObject resetButton;
        public TMP_Text metronomeLabel;
        public TMP_Text volumeLabel;

        [Header("Marcador del tórax")]
        public Renderer chestMarker;
        public Color markerIdle = new Color(0.25f, 0.55f, 1f, 0.35f);
        public Color markerReady = new Color(0.2f, 0.85f, 0.35f, 0.5f);
        public Color markerPressed = new Color(1f, 0.85f, 0.2f, 0.65f);
        public Color markerWarning = new Color(1f, 0.45f, 0.1f, 0.5f);

        [Header("Sonidos")]
        public AudioSource feedbackSource;
        public AudioClip startClip;
        public AudioClip finishClip;
        [Tooltip("Voz del cierre del caso (opcional). Suena un instante después del sonido de fin.")]
        public AudioClip closureClip;
        [Min(2f)] public float closureSeconds = 8f;

        [Header("Aviso de profundidad")]
        [Tooltip("Si la mediana del recorrido del mando en las últimas compresiones queda por debajo, se sugiere empujar más.")]
        public float pushThreshold = RcpPushHint.DefaultThreshold;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        MaterialPropertyBlock block;
        Color currentMarkerColor;
        float nextRefresh;
        int hintId = -1;
        int counterShown = -1;
        bool metronomeShown;
        float volumeShown = -1f;
        RcpPushHint pushHint;
        float closureUntil, closureVoiceAt;
        bool closureVoicePlaying;

        const string Note = "Es una práctica: los mandos no miden la fuerza ni qué tan hondo comprimes. No es una evaluación médica.";

        void OnEnable()
        {
            if (session != null) session.StateChanged += OnStateChanged;
            if (detector != null) detector.CompressionDetected += OnCompression;
        }

        void OnDisable()
        {
            if (session != null) session.StateChanged -= OnStateChanged;
            if (detector != null) detector.CompressionDetected -= OnCompression;
        }

        void Start()
        {
            block = new MaterialPropertyBlock();
            pushHint = new RcpPushHint(RcpPushHint.DefaultWindow, pushThreshold);
            if (noteText != null) noteText.text = Note;
            currentMarkerColor = Color.clear;
            ApplyState(session != null ? session.State : RcpSessionState.Inactiva, false);
            RefreshMetronomeLabels(true);
        }

        void Update()
        {
            if (session == null) return;
            RefreshMetronomeLabels(false);
            UpdateMarker();
            if (closureUntil > 0f) UpdateClosure();

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + refreshInterval;

            switch (session.State)
            {
                case RcpSessionState.Preparacion:
                    float placed = session.PreparationProgress;
                    metricsText.SetText("Manos colocadas: {0:0} %", placed * 100f);
                    SetBar(placed);
                    if (timeText != null) timeText.text = "";
                    SetHint(HintForPlacement());
                    break;
                case RcpSessionState.Activa:
                    bool hideRate = session.challenge && !session.aidsUsed;
                    float rate = hideRate ? 0f : session.CurrentRate;
                    bool timed = session.sessionDuration > 0f;
                    if (counterText != null && counterShown != session.Compressions)
                    {
                        counterShown = session.Compressions;
                        counterText.SetText("{0}", counterShown);
                    }
                    if (gauge != null) gauge.SetRate(rate);
                    if (hideRate) metricsText.text = "Ritmo oculto en el reto";
                    else if (rate > 0f) metricsText.SetText("Ritmo: {0:0} por minuto", rate);
                    else metricsText.text = "Ritmo: --";
                    if (timed)
                    {
                        SetBar(session.Remaining / session.sessionDuration);
                        if (timeText != null) timeText.SetText("Quedan {0:0} s", Mathf.Ceil(session.Remaining));
                    }
                    else
                    {
                        SetBar(1f);
                        if (timeText != null) timeText.SetText("{0:0} s", session.Elapsed);
                    }
                    SetHint(HintForActive(rate));
                    break;
            }
        }

        void SetBar(float fraction)
        {
            if (timeFill == null) return;
            float h = timeFill.size.y;
            float w = Mathf.Max(.045f, timeBarWidth * Mathf.Clamp01(fraction));
            timeFill.size = new Vector2(w, h);
            var p = timeFill.transform.localPosition;
            timeFill.transform.localPosition = new Vector3(-timeBarWidth * .5f + w * .5f, p.y, p.z);
        }

        void OnStateChanged(RcpSessionState state) => ApplyState(state, true);

        void OnCompression(RcpCompression compression)
        {
            if (session != null && session.State == RcpSessionState.Activa && pushHint != null) pushHint.Add(compression.controllerTravel);
        }

        /// <summary>Tras el cierre del caso, deja el consejo habitual y suena la voz un instante después del sonido de fin.</summary>
        void UpdateClosure()
        {
            if (session.State != RcpSessionState.Finalizada) { closureUntil = closureVoiceAt = 0f; return; }
            float now = Time.unscaledTime;
            if (closureVoiceAt > 0f && now >= closureVoiceAt)
            {
                closureVoiceAt = 0f;
                if (feedbackSource != null && closureClip != null) { feedbackSource.PlayOneShot(closureClip); closureVoicePlaying = true; }
            }
            if (now >= closureUntil)
            {
                closureUntil = 0f;
                hintText.text = RcpFeedback.Advice(session.Results);
            }
        }

        static void Style(TMP_Text t, Vector3 position, Vector2 bounds, float size, TextAlignmentOptions align, Color? color = null)
        {
            if (t == null) return;
            t.rectTransform.localPosition = position;
            t.rectTransform.sizeDelta = bounds;
            t.enableAutoSizing = true;
            t.fontSize = size; t.fontSizeMax = size; t.fontSizeMin = size * .7f;
            t.alignment = align;
            if (color.HasValue) t.color = color.Value;
        }

        void ApplyState(RcpSessionState state, bool playSound)
        {
            if (startButton != null) startButton.SetActive(state == RcpSessionState.Inactiva);
            if (finishButton != null) finishButton.SetActive(state == RcpSessionState.Preparacion || state == RcpSessionState.Activa);
            if (resetButton != null) resetButton.SetActive(state == RcpSessionState.Finalizada);
            bool live = state == RcpSessionState.Preparacion || state == RcpSessionState.Activa;
            if (idleGroup != null) idleGroup.SetActive(state == RcpSessionState.Inactiva);
            if (liveGroup != null) liveGroup.SetActive(live);
            if (counterGroup != null) counterGroup.SetActive(state == RcpSessionState.Activa);
            if (gauge != null) gauge.gameObject.SetActive(state == RcpSessionState.Activa);
            if (timeText != null) timeText.gameObject.SetActive(live);
            hintId = -1;
            counterShown = -1;
            nextRefresh = 0f;
            if (pushHint != null) pushHint.Clear();
            closureUntil = closureVoiceAt = 0f;
            if (closureVoicePlaying && feedbackSource != null) { feedbackSource.Stop(); }
            closureVoicePlaying = false;
            var white = new Color(.96f, .98f, 1f);

            switch (state)
            {
                case RcpSessionState.Inactiva:
                    stateText.text = "Práctica de RCP";
                    Style(metricsText, new Vector3(0, -.165f, -.03f), new Vector2(.98f, .07f), .32f, TextAlignmentOptions.Center, new Color(.18f, .77f, .71f));
                    metricsText.text = "Toca INICIAR en la consola para empezar.";
                    hintText.text = "Ponte junto a la camilla, en la zona azul del suelo.";
                    break;
                case RcpSessionState.Preparacion:
                    stateText.text = "Prepárate";
                    Style(metricsText, new Vector3(0, .1f, -.03f), new Vector2(.98f, .2f), .56f, TextAlignmentOptions.Center, white);
                    hintText.text = "";
                    if (playSound) Play(startClip);
                    break;
                case RcpSessionState.Activa:
                    stateText.text = session.challenge ? "Reto en marcha" : "Práctica en marcha";
                    Style(metricsText, new Vector3(0, -.158f, -.03f), new Vector2(.98f, .06f), .32f, TextAlignmentOptions.Center, white);
                    if (playSound) Play(startClip);
                    break;
                case RcpSessionState.Finalizada:
                    stateText.text = "Tus resultados";
                    Style(metricsText, new Vector3(0, .03f, -.03f), new Vector2(1.0f, .56f), .39f, TextAlignmentOptions.TopLeft, white);
                    ShowResults(session.Results, playSound);
                    if (playSound) Play(finishClip);
                    break;
            }
        }

        void ShowResults(RcpResults r, bool showClosure)
        {
            metricsText.text = RcpFeedback.PanelReport(r);
            hintText.text = RcpFeedback.Advice(r);
            if (showClosure && RcpFeedback.ShowsClosure(r))
            {
                // Cierre del caso en el aviso inferior; los resultados siguen visibles arriba.
                hintText.text = RcpFeedback.ClosureMessage;
                float voice = closureClip != null ? closureClip.length + 1.5f : 0f;
                closureUntil = Time.unscaledTime + Mathf.Max(closureSeconds, voice);
                closureVoiceAt = closureClip != null ? Time.unscaledTime + 1f : 0f;
            }
        }

        int HintForPlacement()
        {
            switch (detector.Status)
            {
                case RcpHandStatus.EnZona: return 0;
                case RcpHandStatus.ManosSeparadas: return 1;
                case RcpHandStatus.SinSeguimiento: return 2;
                case RcpHandStatus.Desplazandose: return 3;
                default: return 4;
            }
        }

        int HintForActive(float rate)
        {
            if (detector.Status != RcpHandStatus.EnZona) return HintForPlacement();
            if (!detector.LastReturnComplete) return 5;
            if (rate <= 0f) return 6;
            if (rate < session.targetRateMin) return 7;
            if (rate > session.targetRateMax) return 8;
            return pushHint != null && pushHint.Active ? 10 : 9;
        }

        static readonly string[] Hints =
        {
            "Bien puestas. Mantén las manos sobre el marcador.",
            "Junta las manos: una encima de la otra, en el centro del pecho.",
            "Los sensores perdieron tus manos. Mantén los mandos a la vista.",
            "Quédate quieto junto a la camilla: no se cuenta mientras caminas o giras.",
            "Pon las dos manos sobre el marcador azul, en el centro del pecho.",
            "¿Dejaste subir el pecho? Sube las manos del todo antes de empujar otra vez.",
            "Empuja hacia abajo y deja que el pecho suba por completo.",
            "Más rápido: sigue el ritmo del metrónomo.",
            "Más despacio: sigue el ritmo del metrónomo.",
            "¡Buen ritmo! Sigue así y deja subir el pecho.",
            "Empuja un poco más hondo, con calma, y deja subir el pecho."
        };

        void SetHint(int id)
        {
            if (session.challenge && !session.aidsUsed && id != 2 && id != 3)
            {
                hintId = -1;
                hintText.text = "Reto en marcha, sin ayudas. ¡Tú puedes! Verás tus resultados al terminar.";
                return;
            }
            if (id == hintId) return;
            hintId = id;
            hintText.text = Hints[id];
        }

        void RefreshMetronomeLabels(bool force)
        {
            if (metronome == null) return;
            if (force || metronome.isOn != metronomeShown)
            {
                metronomeShown = metronome.isOn;
                if (metronomeLabel != null) metronomeLabel.text = metronomeShown ? "METRÓNOMO\nSÍ" : "METRÓNOMO\nNO";
            }
            if (force || !Mathf.Approximately(metronome.volume, volumeShown))
            {
                volumeShown = metronome.volume;
                if (volumeLabel != null) volumeLabel.SetText("VOLUMEN\n{0:0}%", volumeShown * 100f);
            }
        }

        void UpdateMarker()
        {
            if (chestMarker == null || detector == null) return;
            bool running = session.State == RcpSessionState.Preparacion || session.State == RcpSessionState.Activa;
            bool visible = (markerAid && running) || demoMarker;
            if (chestMarker.enabled != visible) chestMarker.enabled = visible;
            if (!visible) return;

            Color target = markerIdle;
            if (!running) target = markerIdle; // tutorial guiado: zona azul, sin confundirla con el estado "bien colocadas"
            else if (detector.Status == RcpHandStatus.EnZona) target = detector.IsPressed ? markerPressed : markerReady;
            else if (detector.Status == RcpHandStatus.ManosSeparadas || detector.Status == RcpHandStatus.Desplazandose) target = markerWarning;

            if (target == currentMarkerColor) return;
            currentMarkerColor = target;
            block.SetColor(BaseColorId, target);
            chestMarker.SetPropertyBlock(block);
        }

        void Play(AudioClip clip)
        {
            if (feedbackSource != null && clip != null) feedbackSource.PlayOneShot(clip);
        }
    }
}

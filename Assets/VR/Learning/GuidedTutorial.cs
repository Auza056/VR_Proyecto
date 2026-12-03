using System.Collections;
using HospitalVR.Interaction;
using HospitalVR.Presentation;
using HospitalVR.RCP;
using TMPro;
using UnityEngine;

namespace HospitalVR.Learning
{
    /// <summary>
    /// Tutorial guiado en modo espectador: la máquina demuestra el procedimiento con dos manos fantasma
    /// y el usuario solo mira. No usa el detector ni la sesión de práctica, así que nunca cuenta compresiones
    /// ni toca los resultados. Todo es función del tiempo de cada paso: pausar es congelar ese tiempo.
    /// </summary>
    public sealed class GuidedTutorial : MonoBehaviour
    {
        public struct Step
        {
            public string title, text, why;
            public float duration;
            public Step(string title, string text, string why, float duration) { this.title = title; this.text = text; this.why = why; this.duration = duration; }
        }

        /// <summary>Los ocho pasos. El último no avanza solo: espera la decisión del usuario.</summary>
        public static readonly Step[] Steps =
        {
            new Step("¿Es seguro acercarse?", "Mira a tu alrededor antes de acercarte.", "Si te lastimas, no podrás ayudar.", 9f),
            new Step("¿Responde?", "Háblale fuerte y dale dos toques suaves en los hombros.", "Si no responde, puede ser un paro cardíaco.", 10f),
            new Step("¿Respira normalmente?", "Mira su pecho: ¿sube y baja con normalidad?", "Si no respira o solo boquea, actúa ya.", 8.5f),
            new Step("Pide ayuda", "Pide ayuda en voz alta o por teléfono.", "Cuanto antes llegue la ayuda, más posibilidades tiene.", 10f),
            new Step("Coloca las manos", "Centro del pecho, brazos rectos y hombros encima de las manos.", "Así empujas mejor y te cansas menos.", 8f),
            new Step("Comprime fuerte y rápido", "100 a 120 por minuto. Deja que el pecho suba del todo.", "Así la sangre sigue llegando al cerebro.", 12f),
            new Step("No pares", "Sigue hasta que llegue la ayuda o el DEA. Si estás cansado, cambia con otra persona.", "Cada pausa deja al cerebro sin sangre.", 9f),
            new Step("¡Ahora tú!", "Ya viste todo el procedimiento. ¿Quieres probarlo?", "Practicar te ayuda a recordarlo.", 0f),
        };

        public const int CountdownSeconds = 5;
        public const float Bpm = 110f;
        const float CompressionLead = .9f;

        [Header("Enlaces")]
        public TrainingFlow flow;
        public TrainingMenu menu;
        public PlayerHeightCalibrator height;
        [Tooltip("Lugar donde se coloca la cabeza del jugador (a 1,2-1,5 m del tórax).")]
        public Transform observePoint;

        [Header("Mundo")]
        [Tooltip("Todo lo que se ve durante el tutorial. Se apaga al salir.")]
        public GameObject visuals;
        public Transform leftHand, rightHand;
        public SpriteRenderer floorRing, chestRing;
        public Transform bubble;
        public TMP_Text bubbleText;
        public Transform bubbleAnchor;

        [Header("Panel")]
        public Transform panel;
        public Transform panelAnchor;
        public TMP_Text stepText, titleText, bodyText, whyText;
        public GameObject countGroup;
        public TMP_Text countNumber, countCaption;
        public GameObject cardGroup;
        public TMP_Text[] cardRows;
        public SpriteRenderer[] cardBadges;
        public GameObject finalGroup;
        public SpriteRenderer progressFill;
        public float progressWidth = .8f;
        public GameObject pauseButton, nextButton;
        public TMP_Text pauseLabel;

        [Tooltip("Paneles y letreros que distraen de la demostración. Se ocultan al empezar y se restauran al salir.")]
        public GameObject[] hideDuringTutorial;
        bool[] hiddenStates;

        [Header("Audio")]
        public AudioSource clickSource;
        [Tooltip("Voz del tutorial. Opcional: si falta o no hay clips, el tutorial funciona en silencio.")]
        public AudioSource voiceSource;
        [Tooltip("Un clip por paso (8), en el orden de Steps. Los vacíos se omiten.")]
        public AudioClip[] voiceClips;
        [Range(0f, 1f)] public float voiceVolume = 1f;

        [Header("Pecho que se hunde")]
        public ChestCompressionVisual chestVisual;

        public bool IsRunning { get; private set; }
        public bool Paused { get; private set; }
        public int StepIndex { get; private set; }
        public float StepTime { get; private set; }

        Coroutine runner;
        int jump = -1;
        bool restart;
        Vector3 entryLeft, entryRight;
        Quaternion entryRotation;
        float runTime, bubbleScale, lastBeatTime = -10f;
        int lastBeat = -1, lastCount = -1;
        string bubbleMessage = "";
        float handsAppear;
        const float VoiceGrace = 6f;

        Transform Chest => flow.session.detector.chest.transform;
        Transform Cam => height && height.origin && height.origin.Camera ? height.origin.Camera.transform : Camera.main ? Camera.main.transform : null;

        // ---------- Ciclo de vida ----------
        public void Begin()
        {
            if (IsRunning || !flow) return;
            IsRunning = true; Paused = false; StepIndex = 0; StepTime = 0f; jump = -1; runTime = 0f;
            flow.CancelPractice();
            if (menu) menu.gameObject.SetActive(false);
            HideDistractions();
            PlacePlayer();
            if (visuals) visuals.SetActive(true);
            SetHandsPose(Rest(true), Rest(false), HandRotation());
            handsAppear = 0f;
            ApplyHandScale(0f);
            if (finalGroup) finalGroup.SetActive(false);
            runner = StartCoroutine(Run());
        }

        void PlacePlayer()
        {
            if (!observePoint || !height) return;
            var look = Chest.position - observePoint.position;
            height.PlaceAt(observePoint.position, look);
        }

        /// <summary>Detiene todo (corrutina, sonido, animaciones) y deja la escena como estaba.</summary>
        void Cleanup()
        {
            if (runner != null) { StopCoroutine(runner); runner = null; }
            if (clickSource) clickSource.Stop();
            if (voiceSource) voiceSource.Stop();
            if (chestVisual) { chestVisual.demoActive = false; chestVisual.demoDepth = 0f; }
            if (flow && flow.rcpPanel) flow.rcpPanel.demoMarker = false;
            if (visuals) visuals.SetActive(false);
            RestoreDistractions();
            IsRunning = false; Paused = false; lastBeat = -1; lastCount = -1;
        }

        void OnDisable() { if (IsRunning) Cleanup(); }

        void HideDistractions()
        {
            if (hideDuringTutorial == null) return;
            hiddenStates = new bool[hideDuringTutorial.Length];
            for (int i = 0; i < hideDuringTutorial.Length; i++)
            {
                var go = hideDuringTutorial[i]; if (!go) continue;
                hiddenStates[i] = go.activeSelf; go.SetActive(false);
            }
        }

        void RestoreDistractions()
        {
            if (hideDuringTutorial == null || hiddenStates == null) return;
            for (int i = 0; i < hideDuringTutorial.Length && i < hiddenStates.Length; i++)
                if (hideDuringTutorial[i]) hideDuringTutorial[i].SetActive(hiddenStates[i]);
            hiddenStates = null;
        }

        /// <summary>Sale del tutorial: vuelve al menú de portada y recentra al jugador.</summary>
        public void Exit() => Finish(true, false);
        public void BackToMenu() => Finish(true, false);

        /// <summary>Sale del tutorial y empieza la práctica directa (el jugador ya está junto a la camilla).</summary>
        public void PracticeNow() => Finish(false, true);

        void Finish(bool recenter, bool practice)
        {
            if (!IsRunning) return;
            Cleanup();
            if (menu) menu.gameObject.SetActive(true);
            if (practice)
            {
                if (menu) menu.Execute(MenuCommand.Practice); else flow.DirectPractice();
                return;
            }
            if (menu) menu.Execute(MenuCommand.MainMenu);
            if (recenter && height) height.Recenter();
        }

        // ---------- Controles del panel ----------
        public void Next() { if (IsRunning) jump = Mathf.Min(StepIndex + 1, Steps.Length - 1); }
        public void Previous() { if (IsRunning) jump = Mathf.Max(StepIndex - 1, 0); }
        public void TogglePause()
        {
            if (!IsRunning || StepIndex >= Steps.Length - 1) return;
            Paused = !Paused; UpdatePauseLabel();
            if (voiceSource) { if (Paused) voiceSource.Pause(); else voiceSource.UnPause(); }
        }
        /// <summary>Salta directamente a un paso (0-7). Útil para pruebas y capturas.</summary>
        public void GoTo(int index) { if (IsRunning) jump = Mathf.Clamp(index, 0, Steps.Length - 1); }

        /// <summary>Salta a un instante del paso actual. Solo para pruebas y capturas de pantalla.</summary>
        public void SeekTime(float seconds) { if (IsRunning) StepTime = Mathf.Max(0f, seconds); }

        void UpdatePauseLabel() { if (pauseLabel) pauseLabel.text = Paused ? "CONTINUAR" : "PAUSA"; }

        // ---------- Secuencia ----------
        IEnumerator Run()
        {
            int index = 0;
            while (true)
            {
                EnterStep(index);
                while (true)
                {
                    if (!Paused) { StepTime += Time.deltaTime; runTime += Time.deltaTime; }
                    handsAppear = Mathf.Min(1f, handsAppear + Time.deltaTime / .6f);
                    Animate(index, StepTime);
                    if (jump >= 0)
                    {
                        int target = jump; jump = -1;
                        if (target != index) { index = target; break; }
                        EnterStep(index); // volver a empezar este paso
                    }
                    else if (index < Steps.Length - 1 && !Paused && StepTime >= Steps[index].duration && (!VoiceBusy || StepTime >= Steps[index].duration + VoiceGrace))
                    {
                        index++;
                        break;
                    }
                    yield return null;
                }
            }
        }

        void EnterStep(int index)
        {
            StepIndex = index; StepTime = 0f; Paused = false; lastBeat = -1; lastCount = -1;
            entryLeft = leftHand ? leftHand.position : Vector3.zero;
            entryRight = rightHand ? rightHand.position : Vector3.zero;
            entryRotation = leftHand ? leftHand.rotation : Quaternion.identity;
            var step = Steps[index];
            if (stepText) stepText.text = "Paso " + (index + 1) + " de " + Steps.Length;
            if (titleText) titleText.text = step.title;
            if (bodyText) bodyText.text = step.text;
            if (whyText) whyText.text = "<color=#2EC4B6><b>¿Por qué?</b></color>  " + step.why;
            if (countGroup) countGroup.SetActive(index == 2 || index == 5);
            if (countCaption) countCaption.text = index == 2 ? "En la vida real, observa hasta 10 segundos." : index == 5 ? "compresiones" : "";
            if (countNumber) countNumber.text = index == 2 ? CountdownSeconds.ToString() : "0";
            if (cardGroup) cardGroup.SetActive(index == 3);
            if (finalGroup) finalGroup.SetActive(index == Steps.Length - 1);
            bool last = index == Steps.Length - 1;
            if (pauseButton) pauseButton.SetActive(!last);
            if (nextButton) nextButton.SetActive(!last);
            if (progressFill) progressFill.gameObject.SetActive(!last);
            UpdatePauseLabel();
            if (flow && flow.rcpPanel) flow.rcpPanel.demoMarker = index >= 4;
            SetBubble("");
            PlayVoice(index);
        }

        // ---------- Voz ----------
        /// <summary>Si la voz de este paso sigue sonando, el paso espera a que termine (con un máximo).</summary>
        bool VoiceBusy => voiceSource && voiceSource.isPlaying;

        void PlayVoice(int index)
        {
            if (!voiceSource) return;
            voiceSource.Stop();
            var clip = voiceClips != null && index < voiceClips.Length ? voiceClips[index] : null;
            if (!clip) return;
            voiceSource.clip = clip; voiceSource.volume = voiceVolume;
            voiceSource.Play();
        }

        // ---------- Animación ----------
        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        static float Seg(float t, float a, float b) => Ease((t - a) / (b - a));
        /// <summary>Un toque suave: 0, sube a 1 y vuelve a 0 durante "length" segundos.</summary>
        static float Tap(float t, float start, float length) => t < start || t > start + length ? 0f : Mathf.Sin((t - start) / length * Mathf.PI);

        const float Contact = .055f;   // altura de la mano sobre el pecho al apoyarla
        const float Lift = .04f;       // cuánto se levanta al soltar el pecho
        const float Depth = .05f;      // unos 5 cm de compresión
        const float Hover = .22f;

        Vector3 W(float x, float y, float z)
        {
            var c = Chest;
            return c.position + c.right * x + c.up * y + c.forward * z;
        }

        Vector3 Rest(bool left) => W(-.50f, .24f, left ? -.50f : -.18f);

        Quaternion HandRotation()
        {
            var c = Chest;
            return Quaternion.LookRotation(c.right, c.up);
        }

        /// <summary>Cuánto han bajado las manos en las compresiones (0 arriba, 1 abajo del todo).</summary>
        static float Push(int step, float t)
        {
            if (step != 5 && step != 6) return 0f;
            float phase = Mathf.Max(0f, t - (step == 5 ? CompressionLead : .4f)) * Bpm / 60f;
            return .5f * (1f - Mathf.Cos(phase * Mathf.PI * 2f));
        }

        /// <summary>Pose objetivo de cada mano en el paso y el instante dados.</summary>
        void Targets(int step, float t, out Vector3 left, out Vector3 right)
        {
            float bob = Mathf.Sin(runTime * 2.2f) * .012f;
            switch (step)
            {
                case 1:
                {
                    float tap = Tap(t, 2.4f, .5f) + Tap(t, 3.2f, .5f);
                    float y = .15f - (.15f - (Contact + .012f)) * tap;
                    left = W(-.20f, y, .27f); right = W(.19f, y, .27f);
                    return;
                }
                case 4:
                {
                    float y = Mathf.Lerp(Hover, Contact + Lift, Seg(t, 1.2f, 3.2f));
                    left = W(-.055f, y, 0f); right = W(-.045f, y + .045f, .01f);
                    return;
                }
                case 5:
                case 6:
                {
                    float y = Contact + Lift - Depth * Push(step, t);
                    left = W(-.055f, y, 0f); right = W(-.045f, y + .045f, .01f);
                    return;
                }
                case 7:
                    left = W(-.055f, Hover * .8f + bob, 0f); right = W(-.045f, Hover * .8f + .045f + bob, .01f);
                    return;
                default:
                    left = Rest(true) + Vector3.up * bob; right = Rest(false) + Vector3.up * bob;
                    return;
            }
        }

        void Animate(int step, float t)
        {
            Targets(step, t, out var tl, out var tr);
            float transition = step == 1 ? 1.8f : step == 4 ? 1.4f : step == 5 ? .5f : step == 6 ? .6f : 1.0f;
            float k = Ease(t / transition);
            var rotation = HandRotation();
            SetHandsPose(Vector3.Lerp(entryLeft, tl, k), Vector3.Lerp(entryRight, tr, k), Quaternion.Slerp(entryRotation, rotation, k));
            ApplyHandScale(Ease(handsAppear));

            // El pecho del paciente se hunde al mismo ritmo que las manos fantasma.
            if (chestVisual) { chestVisual.demoActive = true; chestVisual.demoDepth = Depth * Push(step, t) * Ease(k); }

            AnimateWorldCues(step, t);
            AnimatePanel(step, t);
        }

        void SetHandsPose(Vector3 left, Vector3 right, Quaternion rotation)
        {
            if (leftHand) leftHand.SetPositionAndRotation(left, rotation);
            if (rightHand) rightHand.SetPositionAndRotation(right, rotation);
        }

        void ApplyHandScale(float s)
        {
            if (leftHand) leftHand.localScale = Vector3.one * s;
            if (rightHand) rightHand.localScale = Vector3.one * s;
        }

        void AnimateWorldCues(int step, float t)
        {
            // Anillo del suelo (paso 1) y anillo del pecho (pasos 3, 5 y 8): aparecen y laten.
            Pulse(floorRing, step == 0, t, new Vector3(2.5f, 3.5f, 1f), .5f);
            Pulse(chestRing, step == 2 || step >= 4, t, new Vector3(.36f, .36f, 1f), 1.2f);

            switch (step)
            {
                case 1: SetBubble(t > 1.0f && t < 8.2f ? "¿Me escucha? ¿Está bien?" : ""); break;
                case 3: SetBubble(t > 1.0f && t < 9.2f ? "¡Llamen a emergencias!\n¡Traigan un DEA!" : ""); break;
                default: SetBubble(""); break;
            }
            AnimateBubble();
        }

        readonly System.Collections.Generic.Dictionary<SpriteRenderer, float> ringAlpha = new System.Collections.Generic.Dictionary<SpriteRenderer, float>();

        void Pulse(SpriteRenderer ring, bool on, float t, Vector3 baseScale, float baseAlpha)
        {
            if (!ring) return;
            ringAlpha.TryGetValue(ring, out float alpha);
            alpha = Mathf.MoveTowards(alpha, on ? 1f : 0f, Time.deltaTime * 3f);
            ringAlpha[ring] = alpha;
            ring.gameObject.SetActive(alpha > .01f);
            if (alpha <= .01f) return;
            float beat = .5f + .5f * Mathf.Sin(runTime * 4.2f);
            ring.transform.localScale = baseScale * (1f + .06f * beat);
            var c = ring.color; c.a = alpha * Mathf.Lerp(.55f, 1f, beat) * Mathf.Clamp01(baseAlpha + .4f);
            ring.color = c;
        }

        void SetBubble(string message)
        {
            bubbleMessage = message;
            if (bubbleText && !string.IsNullOrEmpty(message) && bubbleText.text != message) bubbleText.text = message;
        }

        void AnimateBubble()
        {
            if (!bubble) return;
            bubbleScale = Mathf.MoveTowards(bubbleScale, string.IsNullOrEmpty(bubbleMessage) ? 0f : 1f, Time.deltaTime * 5f);
            bubble.gameObject.SetActive(bubbleScale > .01f);
            bubble.localScale = Vector3.one * Ease(bubbleScale) * (1f + .02f * Mathf.Sin(runTime * 3f));
        }

        void AnimatePanel(int step, float t)
        {
            var s = Steps[step];
            if (progressFill && s.duration > 0f)
            {
                float width = Mathf.Max(.045f, progressWidth * Mathf.Clamp01(t / s.duration));
                progressFill.size = new Vector2(width, progressFill.size.y);
                var p = progressFill.transform.localPosition;
                progressFill.transform.localPosition = new Vector3(-progressWidth * .5f + width * .5f, p.y, p.z);
            }

            if (step == 2 && countNumber)
            {
                int remaining = Mathf.Clamp(Mathf.CeilToInt(CountdownSeconds - (t - 1f)), 0, CountdownSeconds);
                if (remaining != lastCount)
                {
                    lastCount = remaining;
                    countNumber.text = remaining > 0 ? remaining.ToString() : "¡Ya!";
                    lastBeatTime = runTime;
                }
                countNumber.transform.localScale = Vector3.one * (1f + .16f * Mathf.Exp(-(runTime - lastBeatTime) * 7f));
            }
            else if (step == 5 && countNumber)
            {
                float phase = (t - CompressionLead) * Bpm / 60f;
                int beats = phase < .5f ? 0 : Mathf.FloorToInt(phase + .5f);
                if (beats != lastBeat)
                {
                    bool forward = beats > lastBeat;
                    lastBeat = beats;
                    countNumber.text = beats.ToString();
                    lastBeatTime = runTime;
                    if (forward && beats > 0) Click();
                }
                countNumber.transform.localScale = Vector3.one * (1f + .18f * Mathf.Exp(-(runTime - lastBeatTime) * 9f));
            }

            if (step == 3 && cardRows != null)
            {
                for (int i = 0; i < cardRows.Length; i++)
                {
                    bool on = t >= 1.2f + i * 2.4f;
                    if (cardRows[i]) cardRows[i].color = on ? Color.white : new Color(.55f, .63f, .70f);
                    if (cardBadges != null && i < cardBadges.Length && cardBadges[i]) cardBadges[i].color = on ? new Color(.18f, .77f, .71f) : new Color(.11f, .30f, .36f);
                }
            }
        }

        void Click()
        {
            if (!clickSource || !flow || !flow.metronome || !flow.metronome.clip) return;
            // Con la voz sonando, el clic baja para que se entienda lo que dice.
            clickSource.volume = Mathf.Clamp01((flow.metronome.volume + .15f) * (VoiceBusy ? .5f : 1f));
            clickSource.PlayOneShot(flow.metronome.clip);
        }

        // ---------- Orientación hacia el jugador ----------
        void LateUpdate()
        {
            if (!IsRunning) return;
            var cam = Cam;
            if (!cam) return;
            Face(panel, panelAnchor, cam);
            Face(bubble, bubbleAnchor, cam);
        }

        static void Face(Transform item, Transform anchor, Transform cam)
        {
            if (!item) return;
            if (anchor) item.position = anchor.position;
            var away = item.position - cam.position; away.y = 0f;
            if (away.sqrMagnitude > 1e-4f) item.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }
    }
}

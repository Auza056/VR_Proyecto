using System.Linq;
using HospitalVR.Learning;
using HospitalVR.RCP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HospitalVR.Editor
{
    /// <summary>
    /// Fase 2 didáctica: pecho que se hunde en el paciente de la estación, voz del tutorial y voz del cierre.
    /// Es idempotente. MenuRedesignSetup.Apply lo vuelve a ejecutar después de reconstruir el tutorial.
    /// La voz es opcional: busca paso1.wav ... paso8.wav y cierre.wav en la carpeta Voz y, si no existen,
    /// deja los clips vacíos y todo funciona en silencio (ver tools/GenerarVoz.ps1).
    /// </summary>
    public static class DidacticSetup
    {
        const string VoiceFolder = "Assets/VR/Learning/Tutorial/Voz";

        /// <summary>Carga un clip de voz por nombre, en .wav o .mp3 (null si no existe).</summary>
        static AudioClip LoadVoice(string name) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceFolder + "/" + name + ".wav")
            ?? AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceFolder + "/" + name + ".mp3");

        [MenuItem("Hospital VR/Configurar didáctica (fase 2)")]
        public static void ApplyFromMenu()
        {
            var flow = Object.FindAnyObjectByType<TrainingFlow>();
            Apply(flow);
            EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);
            EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Da un clic de confirmación a los botones del recorrido que solo vibraban: el sonido sale del
        /// propio botón (3D) para confirmar cada paso del caso, el teléfono, el DEA y el manual.
        /// </summary>
        public static int AssignMissingButtonSounds(TrainingFlow flow)
        {
            var reference = flow.GetComponentsInChildren<RcpTouchButton>(true).FirstOrDefault(b => b.pressClip);
            var clip = reference ? reference.pressClip : null;
            if (!clip) clip = Object.FindObjectsByType<RcpTouchButton>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(b => b.pressClip).FirstOrDefault(c => c);
            if (!clip) return 0;
            int count = 0;
            foreach (var button in flow.GetComponentsInChildren<RcpTouchButton>(true).Where(b => !b.pressClip))
            {
                var source = button.GetComponent<AudioSource>();
                if (!source) source = button.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false; source.loop = false; source.spatialBlend = .8f; source.volume = .55f;
                source.minDistance = .5f; source.maxDistance = 8f; source.rolloffMode = AudioRolloffMode.Linear;
                button.pressClip = clip; button.feedbackSource = source;
                EditorUtility.SetDirty(button); count++;
            }
            return count;
        }

        public static void Apply(TrainingFlow flow)
        {
            AssignMissingButtonSounds(flow);
            var tutorial = flow.GetComponentInChildren<GuidedTutorial>(true);
            var visual = SetupChest(flow);

            if (tutorial)
            {
                tutorial.chestVisual = visual;
                var voice = tutorial.voiceSource;
                if (!voice)
                {
                    voice = tutorial.gameObject.AddComponent<AudioSource>();
                    tutorial.voiceSource = voice;
                }
                // 2D: la voz se oye igual desde cualquier punto de la sala.
                voice.playOnAwake = false; voice.loop = false; voice.spatialBlend = 0f; voice.volume = 1f;
                tutorial.voiceClips = Enumerable.Range(1, GuidedTutorial.Steps.Length)
                    .Select(i => LoadVoice("paso" + i)).ToArray();
                EditorUtility.SetDirty(tutorial);
            }

            var panel = flow.rcpPanel;
            panel.closureClip = LoadVoice("cierre");
            EditorUtility.SetDirty(panel);
        }

        static ChestCompressionVisual SetupChest(TrainingFlow flow)
        {
            // El paciente de la estación es el padre de la referencia del tórax.
            var patient = flow.session.detector.chest.transform.parent;
            var spine1 = Find(patient, "mixamorig:Spine1");
            var spine2 = Find(patient, "mixamorig:Spine2");
            if (!spine1 || !spine2) { Debug.LogWarning("DidacticSetup: no se encontraron los huesos de la columna del paciente."); return null; }

            var visual = patient.GetComponent<ChestCompressionVisual>();
            if (!visual) visual = patient.gameObject.AddComponent<ChestCompressionVisual>();
            visual.spine1 = spine1; visual.spine2 = spine2;
            // Cuello y hombros cuelgan de la columna alta: se quedan donde están para que solo se hunda el tórax.
            visual.keepInPlace = spine2.Cast<Transform>().ToArray();
            visual.detector = flow.session.detector; visual.session = flow.session;
            EditorUtility.SetDirty(visual);
            return visual;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
    }
}

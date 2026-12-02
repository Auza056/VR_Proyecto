using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HospitalVR.Editor
{
    /// <summary>
    /// Iluminación y postproceso de la sala, aplicados de forma idempotente: sombras suaves en la luz principal,
    /// HDR + Volume global (tonemapping, bloom suave, ajustes de color), SSAO moderado, ambiente en degradado
    /// y una sonda de reflejos cocida (no hay lightmaps). Todo pensado para el Rift a 90 fps.
    /// </summary>
    public static class LightingSetup
    {
        const string RpAsset = "Assets/Settings/PC_RPAsset.asset";
        const string RendererAsset = "Assets/Settings/PC_Renderer.asset";
        const string ProfilePath = "Assets/Settings/HospitalVolumeProfile.asset";
        const string ProbeFolder = "Assets/VR/Presentation/Reflejos";
        const string VolumeName = "PostProcesadoGlobal";
        const string ProbeName = "SondaReflejosSala";

        [MenuItem("Hospital VR/Aplicar iluminación y postproceso")]
        public static void Apply()
        {
            ConfigurePipeline();
            ConfigureSsao();
            ConfigureMainLight();
            ConfigureAmbient();
            var profile = BuildProfile();
            EnsureVolume(profile);
            EnableCameraPostProcessing();
            EnsureProbe();
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
        }

        static void ConfigurePipeline()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(RpAsset);
            var so = new SerializedObject(asset);
            // HDR coherente con el bloom: búfer de 32 bits (R11G11B10), el más ligero.
            so.FindProperty("m_SupportsHDR").boolValue = true;
            so.FindProperty("m_HDRColorBufferPrecision").intValue = 0;
            so.FindProperty("m_ColorGradingMode").intValue = 1;      // HDR
            so.FindProperty("m_ColorGradingLutSize").intValue = 32;
            so.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            so.FindProperty("m_ShadowDistance").floatValue = 18f;
            so.FindProperty("m_ShadowCascadeCount").intValue = 2;
            so.FindProperty("m_Cascade2Split").floatValue = .22f;
            so.FindProperty("m_SoftShadowsSupported").boolValue = true;
            so.FindProperty("m_SoftShadowQuality").intValue = 2;     // media
            so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        static void ConfigureSsao()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAsset);
            var feature = data.rendererFeatures.FirstOrDefault(f => f is ScreenSpaceAmbientOcclusion);
            if (feature == null)
            {
                Debug.LogWarning("LightingSetup: el renderer PC no tiene ScreenSpaceAmbientOcclusion. Añádelo desde el Inspector del renderer.");
                return;
            }
            feature.SetActive(true);
            var so = new SerializedObject(feature);
            so.FindProperty("m_Settings.Source").intValue = 1;            // normales de profundidad
            so.FindProperty("m_Settings.Downsample").boolValue = true;    // mitad de resolución: barato en VR
            so.FindProperty("m_Settings.AfterOpaque").boolValue = false;
            so.FindProperty("m_Settings.Intensity").floatValue = .55f;
            so.FindProperty("m_Settings.Radius").floatValue = .35f;
            so.FindProperty("m_Settings.DirectLightingStrength").floatValue = .25f;
            so.FindProperty("m_Settings.Samples").intValue = 1;           // media
            so.FindProperty("m_Settings.BlurQuality").intValue = 1;       // media
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
        }

        static Light MainLight()
        {
            var sun = RenderSettings.sun;
            if (sun) return sun;
            return Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude)
                .Where(l => l.type == LightType.Directional && l.name == "LuzClinicaPrincipal")
                .OrderByDescending(l => l.enabled).FirstOrDefault();
        }

        static void ConfigureMainLight()
        {
            var sun = MainLight();
            if (!sun) return;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .9f;
            sun.shadowBias = .03f;
            sun.shadowNormalBias = .4f;
            sun.shadowNearPlane = .2f;
            sun.intensity = 1.35f;
            RenderSettings.sun = sun;
            // El techo no debe apagar la luz: el sol hace de luz cenital y solo proyecta sombras de objetos y paredes.
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                string n = r.name.ToLowerInvariant();
                if (n.StartsWith("techo")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            EditorUtility.SetDirty(sun);
            // Con sombras, el sol aporta la luz principal: los puntos de la sala quedan como relleno suave.
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l.type != LightType.Point) continue;
                l.intensity = l.name.StartsWith("Relleno") ? .65f : .45f;
                EditorUtility.SetDirty(l);
            }
        }

        static void ConfigureAmbient()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.50f, .56f, .64f);
            RenderSettings.ambientEquatorColor = new Color(.42f, .46f, .50f);
            RenderSettings.ambientGroundColor = new Color(.26f, .26f, .28f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = .8f;
        }

        static VolumeProfile BuildProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "HospitalVolumeProfile";
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            foreach (var c in profile.components.ToArray())
            {
                profile.Remove(c.GetType());
                Object.DestroyImmediate(c, true);
            }

            var tone = profile.Add<UnityEngine.Rendering.Universal.Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            Save(profile, tone);

            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(.12f);
            bloom.scatter.Override(.55f);
            bloom.clamp.Override(8f);
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Half);
            bloom.maxIterations.Override(4);
            Save(profile, bloom);

            var color = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            color.postExposure.Override(.1f);
            color.contrast.Override(8f);
            color.saturation.Override(6f);
            Save(profile, color);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        static void Save(VolumeProfile profile, VolumeComponent component)
        {
            component.name = component.GetType().Name;
            AssetDatabase.AddObjectToAsset(component, profile);
        }

        static void EnsureVolume(VolumeProfile profile)
        {
            var go = GameObject.Find(VolumeName);
            if (!go) go = new GameObject(VolumeName);
            var volume = go.GetComponent<Volume>(); if (!volume) volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);
        }

        static void EnableCameraPostProcessing()
        {
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (cam.cameraType != CameraType.Game) continue;
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (!data) continue;
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None;   // MSAA 4x del asset URP
                EditorUtility.SetDirty(data);
            }
        }

        static void EnsureProbe()
        {
            var go = GameObject.Find(ProbeName);
            if (!go) go = new GameObject(ProbeName);
            go.transform.position = new Vector3(10f, 1.4f, -1.1f);
            var probe = go.GetComponent<ReflectionProbe>(); if (!probe) probe = go.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Baked;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            probe.resolution = 128;
            probe.hdr = true;
            probe.boxProjection = false;
            probe.size = new Vector3(60f, 4.2f, 14f);
            probe.center = Vector3.zero;
            probe.intensity = 1f;
            probe.importance = 1;
            probe.blendDistance = 1f;
            probe.nearClipPlane = .1f;
            probe.farClipPlane = 60f;

            if (!AssetDatabase.IsValidFolder(ProbeFolder)) AssetDatabase.CreateFolder("Assets/VR/Presentation", "Reflejos");
            string path = ProbeFolder + "/SondaReflejosSala.exr";

            // Para que la sonda cocida vea el pasillo y las habitaciones, se marca de forma temporal todo como
            // "Reflection Probe Static" y se restaura al terminar.
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            var original = renderers.Select(r => GameObjectUtility.GetStaticEditorFlags(r.gameObject)).ToArray();
            for (int i = 0; i < renderers.Length; i++)
                GameObjectUtility.SetStaticEditorFlags(renderers[i].gameObject, original[i] | StaticEditorFlags.ReflectionProbeStatic);
            try { Lightmapping.BakeReflectionProbe(probe, path); }
            finally
            {
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i]) GameObjectUtility.SetStaticEditorFlags(renderers[i].gameObject, original[i]);
            }
            AssetDatabase.ImportAsset(path);
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (cube) probe.customBakedTexture = cube;
            EditorUtility.SetDirty(probe);
        }
    }
}

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Gwosc.Editor
{
    /// <summary>Builds the GWOSC scene (the merger) beside the open ones: the director with its data and shaders, the camera, the panel.</summary>
    public static class MergerSetup
    {
        const string Root = "Packages/com.meiyasan.gwosc/Runtime", Ui = Root + "/UI", Data = Root + "/Data/GW150914-", ScenePath = "Assets/Scenes/GWOSC.unity", Shaders = Root + "/Shaders/";

        [MenuItem("Tools/GWOSC/Build the Scene")]
        public static void BuildFromMenu() => Debug.Log("GWOSC: scene saved to " + Build());

        public static string Build()
        {
            var before = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.3f, 0.32f, 0.36f);
                var director = new GameObject("Merger").AddComponent<MergerDirector>();
                director.spacetime = AssetDatabase.LoadAssetAtPath<Shader>(Shaders + "Spacetime.shader");
                director.glowBody = AssetDatabase.LoadAssetAtPath<Shader>(Shaders + "GlowBody.shader");
                director.globe = AssetDatabase.LoadAssetAtPath<Shader>(Shaders + "Globe.shader");
                director.fringe = AssetDatabase.LoadAssetAtPath<Shader>(Shaders + "Fringe.shader");
                director.earthMap = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Data/EarthLand.png");
                director.recorded = new[] { AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "observed-H1.txt"), AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "observed-L1.txt") };
                director.template = new[] { AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "waveform-H1.txt"), AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "waveform-L1.txt") };

                var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
                cam.tag = "MainCamera"; cam.fieldOfView = 40f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 500f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.012f, 0.014f, 0.022f);
                var rot = Quaternion.Euler(34f, 20f, 0f);
                cam.transform.SetPositionAndRotation(-(rot * Vector3.forward) * 36f - rot * Vector3.right * 3.6f - rot * Vector3.up * 4.3f, rot);

                var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Ui + "/Merger Panel Settings.asset");
                if (panel == null) { panel = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(panel, Ui + "/Merger Panel Settings.asset"); }
                panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Ui + "/MergerTheme.tss");
                panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panel.referenceResolution = new Vector2Int(1920, 1080);
                panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                panel.match = 0.5f;
                EditorUtility.SetDirty(panel);
                var ui = new GameObject("HUD", typeof(UIDocument));
                ui.GetComponent<UIDocument>().panelSettings = panel;
                ui.AddComponent<MergerHud>().Wire(director, AssetDatabase.LoadAssetAtPath<StyleSheet>(Ui + "/MergerHud.uss"));

                EditorSceneManager.SaveScene(scene, ScenePath);
                var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
                if (!list.Exists(s => s.path == ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
                AssetDatabase.SaveAssets();
                return ScenePath;
            }
            finally
            {
                if (before.IsValid()) SceneManager.SetActiveScene(before);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}

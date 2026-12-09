using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Gwosc.Editor
{
    /// <summary>
    /// Anything of the merger selected in the Hierarchy saved as an SVG: a part of the scene (the spacetime with its
    /// wave, a body, the Earth, the interferometer or any piece of it) as the game's camera sees it, with nothing
    /// else and its names on it (<see cref="SceneSvg"/>); a part of the HUD (its objects under the HUD's: the strip,
    /// the side menu, the banner, the whole screen) as shapes and text (<see cref="PanelSvg"/>).
    /// From the Hierarchy's menu on it (Save as SVG...), Tools > GWOSC, the button at the Inspector's top, or, with the
    /// Forge Toolkit, the picture camera at the left of its line in the Hierarchy.
    /// </summary>
    [InitializeOnLoad]
    public static class SvgExport
    {
        const string Item = "GameObject/Save as SVG...", ToolsItem = "Tools/GWOSC/Save Selection as SVG...";
        const string FolderKey = "Gwosc.Svg.Folder";

        static SvgExport()
        {
            UnityEditor.Editor.finishedDefaultHeaderGUI += Header;
#if GWOSC_FORGE_TOOLKIT
            // With the Forge Toolkit: the picture camera at the left of the Hierarchy's line, under the pointer,
            // saves that part alone (Source, the Earth, the interferometer, any piece of them, a part of the HUD).
            Forge.Toolkit.HierarchyCameras.Saves.Add(go => CanSave(go) ? () => Save(new[] { go }) : null);
#endif
        }

        [MenuItem(Item, false, 49)] static void FromMenu() => Save(Selection.gameObjects);
        [MenuItem(Item, true)] static bool FromMenuValidate() => Selection.gameObjects.Any(CanSave);
        [MenuItem(ToolsItem, false, 120)] static void FromTools() => Save(Selection.gameObjects);
        [MenuItem(ToolsItem, true)] static bool FromToolsValidate() => FromMenuValidate();

        /// <summary>A part of the merger's scene or of its HUD.</summary>
        public static bool CanSave(GameObject go) => go != null && (go.GetComponent<HudPart>() != null || go.GetComponentInParent<MergerDirector>(true) != null);

        static void Header(UnityEditor.Editor editor)
        {
            if (editor.targets.Length != 1 || editor.target is not GameObject go || !CanSave(go)) return;
            var part = go.GetComponent<HudPart>();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(part != null ? "A part of the HUD: shapes and text" : "As the game's camera sees it, alone, with its names", EditorStyles.miniLabel);
                if (GUILayout.Button("Save as SVG...", GUILayout.Width(110f))) Save(new[] { go });
            }
        }

        /// <summary>Asks where, and saves the selection there: the first part of the HUD in it, if any, else the parts
        /// of the scene in it, together.</summary>
        public static void Save(IList<GameObject> chosen)
        {
            var hud = chosen.Select(g => g != null ? g.GetComponent<HudPart>() : null).FirstOrDefault(p => p != null);
            var scene = chosen.Where(g => g != null && g.GetComponent<HudPart>() == null && g.GetComponentInParent<MergerDirector>(true) != null).ToList();
            string name = hud != null ? hud.name.Replace("HUD: ", "HUD ") : scene.Count == 1 ? scene[0].name : "Merger";
            string svg, problem;
            if (hud != null)
            {
                svg = hud.Svg();
                problem = "the HUD part is not on the screen (show the Game view, and the part, then try again)";
            }
            else
            {
                var director = scene.Select(g => g.GetComponentInParent<MergerDirector>(true)).FirstOrDefault(d => d != null);
                var camera = Camera.main;
                // (The names as the HUD shows them: none when it has them put away.)
                var shownBy = Object.FindAnyObjectByType<MergerHud>();
                IEnumerable<SceneSvg.Label> labels = director != null && (shownBy == null || shownBy.sceneNames) ? director.Labels.Select(l => new SceneSvg.Label { at = l.at, text = l.text, colour = l.colour }).ToList() : null;
                svg = SceneSvg.Write(camera, scene, labels);
                problem = camera == null ? "there is no camera tagged MainCamera" : "nothing of it is shown now (an object of a view not shown, or hidden)";
            }
            if (svg == null) { EditorUtility.DisplayDialog("Save as SVG", $"Could not save {name}: {problem}.", "OK"); return; }
            string folder = EditorPrefs.GetString(FolderKey, Directory.GetCurrentDirectory());
            string path = EditorUtility.SaveFilePanel("Save as SVG", folder, Safe(name) + ".svg", "svg");
            if (string.IsNullOrEmpty(path)) return;
            File.WriteAllText(path, svg);
            EditorPrefs.SetString(FolderKey, Path.GetDirectoryName(path));
            Debug.Log($"GWOSC: {name} saved as SVG to {path} ({svg.Length / 1024} KB)");
        }

        static string Safe(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '-');
            return name.Replace(':', '-').Trim();
        }
    }
}

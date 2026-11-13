using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARChemLab.Editor
{
    public static class Stage3Setup
    {
        private const string MaterialFolder = "Assets/ARChemLab/Materials";

        // Adds the frosted glass lab bench to the Stage 2 scene and wires it to the scanner and element panel.
        [MenuItem("AR ChemLab/Stage 3/Add Lab Bench")]
        public static void AddLabBench()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);

            Directory.CreateDirectory(MaterialFolder);
            var glass = Unlit("LabGlass", new Color(0.035f, 0.07f, 0.1f, 0.72f), true, 2950);
            var glow = Unlit("LabGlow", new Color(0.51f, 0.92f, 0.77f, 1f), false, 2000);
            var zoneFill = Unlit("LabZoneFill", new Color(0.51f, 0.92f, 0.77f, 0.1f), true, 2960);
            var jarGlass = Unlit("LabJarGlass", new Color(0.72f, 0.9f, 1f, 0.11f), true, 3050);
            var jarBase = Unlit("LabJarBase", new Color(0.08f, 0.12f, 0.15f, 1f), false, 2000);
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            var bench = UnityEngine.Object.FindFirstObjectByType<LabBench>(FindObjectsInactive.Include);
            if (bench == null)
                bench = new GameObject("Lab Bench").AddComponent<LabBench>();
            bench.gameObject.SetActive(true);
            var settings = new SerializedObject(bench);
            settings.FindProperty("glass").objectReferenceValue = glass;
            settings.FindProperty("glow").objectReferenceValue = glow;
            settings.FindProperty("zoneFill").objectReferenceValue = zoneFill;
            settings.FindProperty("jarGlass").objectReferenceValue = jarGlass;
            settings.FindProperty("jarBase").objectReferenceValue = jarBase;
            settings.FindProperty("font").objectReferenceValue = font;
            settings.ApplyModifiedPropertiesWithoutUndo();

            Link(UnityEngine.Object.FindFirstObjectByType<LabSurfaceScanner>(), bench);
            Link(UnityEngine.Object.FindFirstObjectByType<ElementSelectionUI>(), bench);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Lab bench added to " + scene.path);
        }

        // Step 3: H and O atoms (CPK colours: hydrogen white, oxygen red), a soft light, and the atom manager.
        [MenuItem("AR ChemLab/Stage 3/Add Atoms")]
        public static void AddAtoms()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Stage2Setup.ScenePath)
                scene = EditorSceneManager.OpenScene(Stage2Setup.ScenePath);
            var bench = UnityEngine.Object.FindFirstObjectByType<LabBench>(FindObjectsInactive.Include);
            if (bench == null)
                throw new InvalidOperationException("Run AR ChemLab > Stage 3 > Add Lab Bench first.");

            Directory.CreateDirectory(MaterialFolder);
            Element("Hydrogen", Lit("AtomHydrogen", new Color(0.95f, 0.96f, 0.97f)), 0.012f);
            Element("Oxygen", Lit("AtomOxygen", new Color(0.9f, 0.2f, 0.17f)), 0.016f);
            var shadow = Unlit("AtomShadow", new Color(0f, 0f, 0f, 0.45f), true, 2970);

            var manager = UnityEngine.Object.FindFirstObjectByType<LabAtoms>(FindObjectsInactive.Include);
            if (manager == null)
                manager = new GameObject("Lab Atoms").AddComponent<LabAtoms>();
            var settings = new SerializedObject(manager);
            settings.FindProperty("bench").objectReferenceValue = bench;
            settings.FindProperty("shadowMaterial").objectReferenceValue = shadow;
            settings.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            settings.ApplyModifiedPropertiesWithoutUndo();
            var panel = new SerializedObject(UnityEngine.Object.FindFirstObjectByType<ElementSelectionUI>());
            panel.FindProperty("atoms").objectReferenceValue = manager;
            panel.ApplyModifiedPropertiesWithoutUndo();

            // A key light from above-left plus flat ambient, so the spheres read as round.
            var light = UnityEngine.Object.FindFirstObjectByType<Light>(FindObjectsInactive.Include);
            if (light == null)
                light = new GameObject("Key Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[AR ChemLab] Atoms added to " + scene.path);
        }

        private static void Element(string name, Material material, float radius)
        {
            var element = AssetDatabase.LoadAssetAtPath<ElementDefinition>("Assets/ARChemLab/Elements/" + name + ".asset");
            if (element == null)
                throw new InvalidOperationException("Missing element asset: " + name);
            element.atomMaterial = material;
            element.atomRadius = radius;
            EditorUtility.SetDirty(element);
        }

        internal static Material Lit(string name, Color color)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.62f);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Link(UnityEngine.Object target, LabBench bench)
        {
            if (target == null)
                throw new InvalidOperationException("Stage 2 scene is missing the scanner or element panel.");
            var settings = new SerializedObject(target);
            settings.FindProperty("bench").objectReferenceValue = bench;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        // URP Unlit, saved as an asset so the transparent shader variant ships in the build.
        internal static Material Unlit(string name, Color color, bool transparent, int queue)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Cull", 0f);
            material.SetFloat("_Surface", transparent ? 1f : 0f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", transparent ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : 1f);
            material.SetFloat("_DstBlend", transparent ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : 0f);
            material.SetFloat("_SrcBlendAlpha", 1f);
            material.SetFloat("_DstBlendAlpha", transparent ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : 0f);
            material.SetFloat("_ZWrite", transparent ? 0f : 1f);
            material.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
            if (transparent)
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            else
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            // URP re-derives the queue from _QueueOffset (-50..50 around 3000) when it validates a material,
            // so the offset is what keeps the glass behind atom labels and the bell jar in front of them.
            if (transparent)
                material.SetFloat("_QueueOffset", Mathf.Clamp(queue - 3000, -50, 50));
            material.renderQueue = queue;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}

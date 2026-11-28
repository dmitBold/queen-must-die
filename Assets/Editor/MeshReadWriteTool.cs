using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NightCycle.Editor
{
    /// <summary>
    /// Окно Tools → Meshes → Read-Write Manager: список моделей с включённым Read/Write,
    /// пометка тех, что нужны Outline (ему нужны вершины меша), и массовое выключение лишнего Read/Write.
    /// Read/Write держит вторую копию меша в памяти CPU. Ничего не меняется, пока не нажата кнопка применения.
    /// Read/Write могут использовать и другие системы (MeshCollider с правкой меша в рантайме, Mesh из кода,
    /// Particle/VFX Shape, Combine Meshes): такие модели выключайте осознанно, после проверки в плеймоде.
    /// </summary>
    public sealed class MeshReadWriteTool : EditorWindow
    {
        private sealed class Row
        {
            public string Path;
            public ModelImporter Importer;
            public bool NeededByOutline;
            public bool Selected;
        }

        private readonly List<Row> _rows = new List<Row>();
        private HashSet<string> _outlineModels = new HashSet<string>();
        private Vector2 _scroll;
        private string _filter = "";
        private bool _onlyUnneeded = true;
        private bool _scanned;
        private int _totalModels;

        [MenuItem("Tools/Meshes/Read-Write Manager")]
        private static void Open()
        {
            GetWindow<MeshReadWriteTool>("Read/Write Manager");
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Scan ищет модели с Read/Write и модели, на которых висит Outline (в префабах проекта и в открытых сценах). "
                + "Outline на модели без Read/Write работает, но без сглаженных нормалей (контур может рваться на гранях).",
                MessageType.Info);

            if (GUILayout.Button("Scan", GUILayout.Height(26)))
            {
                Scan();
            }

            if (!_scanned)
            {
                return;
            }

            int enabled = _rows.Count;
            int needed = _rows.Count(r => r.NeededByOutline);
            EditorGUILayout.LabelField($"Моделей в проекте: {_totalModels}. С Read/Write: {enabled}. Нужны Outline: {needed}. Лишних: {enabled - needed}.");

            using (new EditorGUILayout.HorizontalScope())
            {
                _filter = EditorGUILayout.TextField("Фильтр по пути", _filter);
                _onlyUnneeded = EditorGUILayout.ToggleLeft("только не нужные Outline", _onlyUnneeded, GUILayout.Width(190));
            }

            List<Row> visible = _rows
                .Where(r => (!_onlyUnneeded || !r.NeededByOutline)
                    && (string.IsNullOrEmpty(_filter) || r.Path.IndexOf(_filter, System.StringComparison.OrdinalIgnoreCase) >= 0))
                .ToList();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Выбрать все видимые, не нужные Outline"))
                {
                    foreach (Row r in visible)
                    {
                        r.Selected = !r.NeededByOutline;
                    }
                }

                if (GUILayout.Button("Снять выбор"))
                {
                    foreach (Row r in _rows)
                    {
                        r.Selected = false;
                    }
                }
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (Row r in visible)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    r.Selected = EditorGUILayout.Toggle(r.Selected, GUILayout.Width(18));
                    if (GUILayout.Button(r.Path, EditorStyles.label))
                    {
                        EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(r.Path));
                    }

                    if (r.NeededByOutline)
                    {
                        GUILayout.Label("Outline", GUILayout.Width(55));
                    }
                }
            }

            EditorGUILayout.EndScrollView();

            int selected = _rows.Count(r => r.Selected);
            using (new EditorGUI.DisabledScope(selected == 0))
            {
                if (GUILayout.Button($"Выключить Read/Write у выбранных ({selected})", GUILayout.Height(26))
                    && EditorUtility.DisplayDialog("Read/Write", $"Выключить Read/Write у {selected} моделей? Будет выполнен реимпорт.", "Выключить", "Отмена"))
                {
                    ApplyDisable();
                }
            }
        }

        private void Scan()
        {
            _rows.Clear();
            _outlineModels = CollectOutlineModels();

            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets" });
            _totalModels = guids.Length;
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (path.StartsWith("Assets/_Recovery") || !(AssetImporter.GetAtPath(path) is ModelImporter importer) || !importer.isReadable)
                    {
                        continue;
                    }

                    _rows.Add(new Row { Path = path, Importer = importer, NeededByOutline = _outlineModels.Contains(path) });
                    if (i % 50 == 0)
                    {
                        EditorUtility.DisplayProgressBar("Read/Write Manager", path, (float)i / guids.Length);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            _rows.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            _scanned = true;
        }

        // Модели, меши которых используются рендерерами под Outline: префабы проекта и открытые сцены.
        private static HashSet<string> CollectOutlineModels()
        {
            var result = new HashSet<string>();
            string[] prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            try
            {
                for (int i = 0; i < prefabs.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(prefabs[i]);
                    if (path.StartsWith("Assets/_Recovery") || path.Contains("/Plugins/"))
                    {
                        continue;
                    }

                    GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (root != null)
                    {
                        AddOutlineMeshes(root, result);
                    }

                    if (i % 100 == 0)
                    {
                        EditorUtility.DisplayProgressBar("Read/Write Manager: Outline в префабах", path, (float)i / prefabs.Length);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            foreach (Outline outline in Object.FindObjectsByType<Outline>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                AddOutlineMeshes(outline.gameObject, result);
            }

            return result;
        }

        private static void AddOutlineMeshes(GameObject root, HashSet<string> result)
        {
            foreach (Outline outline in root.GetComponentsInChildren<Outline>(true))
            {
                foreach (MeshFilter filter in outline.GetComponentsInChildren<MeshFilter>(true))
                {
                    AddMesh(filter.sharedMesh, result);
                }

                foreach (SkinnedMeshRenderer skinned in outline.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    AddMesh(skinned.sharedMesh, result);
                }
            }
        }

        private static void AddMesh(Mesh mesh, HashSet<string> result)
        {
            if (mesh == null)
            {
                return;
            }

            string path = AssetDatabase.GetAssetPath(mesh);
            if (!string.IsNullOrEmpty(path))
            {
                result.Add(path);
            }
        }

        private void ApplyDisable()
        {
            List<Row> targets = _rows.Where(r => r.Selected).ToList();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (Row r in targets)
                {
                    r.Importer.isReadable = false;
                    r.Importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"[Read/Write Manager] Read/Write выключен у {targets.Count} моделей.");
            Scan();
        }
    }
}

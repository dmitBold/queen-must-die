using System;
using System.Collections.Generic;
using System.Linq;
using Cards;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CardData))]
public class DayCardInspector : Editor
{
    public override void OnInspectorGUI()
    {
        if (GUILayout.Button("Открыть дерево диалога")) DayTreeWindow.Open((CardData)target);
        DrawDefaultInspector();
    }
}

public class DayTreeWindow : EditorWindow
{
    [Serializable] class Entry { public string ru, en, source; }
    [Serializable] class Catalogue { public Entry[] entries; }
    [SerializeField] CardData card;
    readonly Dictionary<string, Entry> translations = new();
    List<DialogueNode> clipboard;
    Vector2 pan = new(24, 40), scroll;
    float zoom = 1;
    int selected, language = 2;
    DialogueNode drag;
    const float Panel = 410;

    [MenuItem("Tools/Дневные диалоги")]
    static void ShowWindow() => Open(Selection.activeObject as CardData);

    public static void Open(CardData value)
    {
        var window = GetWindow<DayTreeWindow>("Дневные диалоги");
        window.card = value;
        window.selected = 0;
        window.minSize = new Vector2(800, 450);
    }

    void OnEnable()
    {
        Undo.undoRedoPerformed += Repaint;
        foreach (var e in JsonUtility.FromJson<Catalogue>(Resources.Load<TextAsset>("GameEnglish").text).entries)
        {
            translations[e.ru] = e;
            if (!string.IsNullOrEmpty(e.source)) translations[e.source] = e;
        }
    }

    void OnDisable() => Undo.undoRedoPerformed -= Repaint;

    void Change(Action action)
    {
        Undo.RecordObject(card, "Изменение диалога");
        action();
        EditorUtility.SetDirty(card);
        Repaint();
        GUIUtility.ExitGUI();
    }

    IEnumerable<DialogueNode> Branch(DialogueNode root)
    {
        yield return root;
        foreach (var answer in new[] { root.left, root.right })
            if (!string.IsNullOrEmpty(answer.next))
                foreach (var child in Branch(card.FindNode(answer.next))) yield return child;
    }

    void Arrange()
    {
        int row = 0;
        float Place(DialogueNode n, int depth)
        {
            var children = new[] { n.left, n.right }.Where(c => !string.IsNullOrEmpty(c.next))
                .Select(c => Place(card.FindNode(c.next), depth + 1)).ToArray();
            float y = children.Length == 0 ? row++ * 160 : children.Average();
            n.position = new Vector2(depth * 310, y);
            return y;
        }
        Place(card.nodes[0], 0);
        pan = new Vector2(24, 40);
    }

    static DialogueNode Clone(DialogueNode n) => JsonUtility.FromJson<DialogueNode>(JsonUtility.ToJson(n));
    static string Id() => Guid.NewGuid().ToString("N");

    void Attach(Choice answer, List<DialogueNode> source)
    {
        var ids = source.ToDictionary(n => n.id, n => Id());
        answer.next = ids[source[0].id];
        selected = card.nodes.Count;
        foreach (var original in source)
        {
            var node = Clone(original);
            node.id = ids[node.id];
            foreach (var line in node.lines) line.rewardId = Id();
            foreach (var c in new[] { node.left, node.right })
            {
                c.rewardId = Id();
                if (!string.IsNullOrEmpty(c.next)) c.next = ids[c.next];
            }
            card.nodes.Add(node);
        }
        Arrange();
        pan -= card.nodes[selected].position * zoom;
    }

    void OnGUI()
    {
        GUILayout.BeginHorizontal(EditorStyles.toolbar);
        var value = (CardData)EditorGUILayout.ObjectField(card, typeof(CardData), false, GUILayout.Width(210));
        if (value != card) { card = value; selected = 0; pan = new(24, 40); }
        language = GUILayout.Toolbar(language, new[] { "RU", "EN", "RU + EN" }, GUILayout.Width(165));
        if (card && GUILayout.Button("Расставить")) Change(Arrange);
        if (card && GUILayout.Button("Проверить"))
        {
            var issues = new List<string>();
            for (int i = 0; i < card.nodes.Count; i++)
            {
                var n = card.nodes[i];
                if (n.lines.Count == 0 || n.lines.Any(l => string.IsNullOrWhiteSpace(l.text)))
                    issues.Add($"№ {i+1} — отсутствует реплика");
                foreach (var answer in new[] { n.left, n.right })
                {
                    if (string.IsNullOrWhiteSpace(answer.text)) issues.Add($"№ {i+1} — пустой ответ");
                    if (!string.IsNullOrEmpty(answer.next) && card.FindNode(answer.next) == null)
                        issues.Add($"№ {i+1} — отсутствует продолжение");
                }
            }
            EditorUtility.DisplayDialog("Проверка диалога", issues.Count == 0 ? "Реплики и ответы заполнены, ссылки найдены." : string.Join("\n", issues), "Закрыть");
        }
        if (card && GUILayout.Button("Сохранить")) AssetDatabase.SaveAssetIfDirty(card);
        GUILayout.EndHorizontal();
        if (!card) return;
        selected = Mathf.Clamp(selected, 0, card.nodes.Count - 1);
        float width = position.width - Panel;
        GUI.BeginGroup(new Rect(0, 22, width, position.height - 22));
        Canvas(width);
        GUI.EndGroup();
        GUILayout.BeginArea(new Rect(width, 24, Panel - 8, position.height - 28));
        scroll = EditorGUILayout.BeginScrollView(scroll);
        var so = new SerializedObject(card);
        var node = card.nodes[selected];
        var data = so.FindProperty("nodes").GetArrayElementAtIndex(selected);
        if (GUILayout.Button("Копировать ветку")) clipboard = Branch(node).Select(Clone).ToList();
        for (int i = 0; i < node.lines.Count; i++)
        {
            EditorGUILayout.BeginVertical("box");
            var line = data.FindPropertyRelative("lines").GetArrayElementAtIndex(i);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label($"Реплика {i+1}", EditorStyles.boldLabel);
            if (i > 0 && GUILayout.Button("↑")) Change(() => (node.lines[i-1], node.lines[i]) = (node.lines[i], node.lines[i-1]));
            if (node.lines.Count > 1 && GUILayout.Button("Убрать")) Change(() => node.lines.RemoveAt(i));
            EditorGUILayout.EndHorizontal();
            TextField(line.FindPropertyRelative("text"));
            Field(line, "emotion", "Эмоция");
            Field(line, "reward", "Награда");
            EditorGUILayout.EndVertical();
        }
        if (GUILayout.Button("+ Реплика")) Change(() => node.lines.Add(new DialogueLine()));
        Answer(data, node.left, "left", "Левый ответ");
        Answer(data, node.right, "right", "Правый ответ");
        so.ApplyModifiedProperties();
        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    void Canvas(float width)
    {
        var e = Event.current;
        var m = e.mousePosition;
        bool inside = m.x >= 0 && m.x < width && m.y >= 0 && m.y < position.height - 22;
        if (inside && e.type == EventType.ScrollWheel)
        {
            float z = Mathf.Clamp(zoom - e.delta.y * .04f, .35f, 1.6f);
            pan = m - (m - pan) * z / zoom;
            zoom = z;
            e.Use();
        }
        if (e.rawType == EventType.MouseUp) drag = null;
        if (inside && e.type == EventType.MouseDrag)
        {
            if (drag == null) pan += e.delta;
            else
            {
                Undo.RecordObject(card, "Перемещение узла");
                drag.position += e.delta / zoom;
                EditorUtility.SetDirty(card);
            }
            e.Use();
        }
        Vector2 Pos(DialogueNode n) => pan + n.position * zoom;
        foreach (var n in card.nodes)
        {
            foreach (var c in new[] { n.left, n.right })
            {
                if (string.IsNullOrEmpty(c.next) || card.FindNode(c.next) == null) continue;
                var from = Pos(n) + new Vector2(246, c == n.left ? 81 : 109) * zoom;
                var to = Pos(card.FindNode(c.next)) + Vector2.up * 62 * zoom;
                var d = Vector2.right * 35 * zoom;
                Handles.DrawBezier(from, to, from + d, to - d, Color.cyan, null, 2);
            }
        }
        var style = new GUIStyle(EditorStyles.whiteLabel) { fontSize = Mathf.RoundToInt(12 * zoom), clipping = TextClipping.Clip };
        for (int i = 0; i < card.nodes.Count; i++)
        {
            var n = card.nodes[i];
            var rect = new Rect(Pos(n), new Vector2(246, 128) * zoom);
            EditorGUI.DrawRect(rect, selected == i ? new Color(.16f,.36f,.43f) : new Color(.18f,.2f,.24f));
            void Label(int y, string text) => GUI.Label(new Rect(rect.position + new Vector2(7,y)*zoom, new Vector2(232,24)*zoom), text, style);
            Label(4, $"№ {i+1}     Реплик {n.lines.Count}");
            Label(33, Display(n.lines.FirstOrDefault()?.text));
            Label(69, Caption(n.left));
            Label(97, Caption(n.right));
            if (inside && e.type == EventType.MouseDown && e.button == 0 && rect.Contains(m))
            {
                selected = i;
                drag = n;
                scroll = Vector2.zero;
                GUI.FocusControl(null);
                e.Use();
            }
        }
    }

    string Caption(Choice answer) => (string.IsNullOrEmpty(answer.next) ? "■ " : "→ ") + Display(answer.text);
    Entry Lookup(string text) => translations.TryGetValue((text ?? "").Trim().Replace("\r\n","\n"), out var entry) ? entry : null;
    string Display(string text) => language == 1 ? Lookup(text)?.en ?? "—" : text ?? "";

    void TextField(SerializedProperty text)
    {
        var entry = Lookup(text.stringValue);
        if (language != 1)
        {
            EditorGUI.BeginChangeCheck();
            string ru = EditorGUILayout.TextArea(entry != null && entry.source == text.stringValue ? entry.ru : text.stringValue, EditorStyles.textArea, GUILayout.MinHeight(44));
            if (EditorGUI.EndChangeCheck()) text.stringValue = ru;
        }
        if (language != 0) EditorGUILayout.HelpBox(Lookup(text.stringValue)?.en ?? "Нет перевода в GameEnglish", MessageType.None);
    }

    static void Field(SerializedProperty p, string key, string label) =>
        EditorGUILayout.PropertyField(p.FindPropertyRelative(key), new GUIContent(label), true);

    void Answer(SerializedProperty node, Choice answer, string side, string title)
    {
        var p = node.FindPropertyRelative(side);
        EditorGUILayout.BeginVertical("box");
        GUILayout.Label(title, EditorStyles.boldLabel);
        TextField(p.FindPropertyRelative("text"));
        Field(p,"requiredItem","Требуемый предмет");
        Field(p,"consumeRequiredItem","Расходовать");
        Field(p,"requiredFlags","Требуемые флаги");
        Field(p,"effects","Изменения статов");
        Field(p,"addFlags","Добавить флаги");
        Field(p,"addFlagsIf","Только при наличии флага");
        Field(p,"removeFlags","Снять флаги");
        Field(p,"rewardItem","Выдать предмет");
        Field(p,"rewardAmount","Количество");
        Field(p,"rewardNote","Записка");
        Field(p,"quest","Квест");
        Field(p,"saveGrantStatus","Однократная выдача");
        if (string.IsNullOrEmpty(answer.next))
        {
            GUILayout.Label("Завершение разговора", EditorStyles.boldLabel);
            Field(p,"emotion","Эмоция реакции");
            var lines = p.FindPropertyRelative("reactionText");
            for (int i = 0; i < lines.arraySize; i++)
            {
                TextField(lines.GetArrayElementAtIndex(i));
                if (GUILayout.Button("Убрать строку реакции")) { lines.DeleteArrayElementAtIndex(i); break; }
            }
            if (GUILayout.Button("+ Строка реакции"))
            {
                lines.arraySize++;
                lines.GetArrayElementAtIndex(lines.arraySize-1).stringValue = "";
            }
            if (GUILayout.Button("+ Продолжить разговор")) Change(() => Attach(answer, new() { new DialogueNode() }));
            if (clipboard != null && GUILayout.Button("Вставить копию ветки")) Change(() => Attach(answer, clipboard));
        }
        else if (GUILayout.Button("Удалить продолжение") && EditorUtility.DisplayDialog("Удалить ветку?", "Будут удалены все дочерние узлы.", "Удалить", "Отмена"))
        {
            Change(() => {
                var parent = card.nodes[selected];
                var removed = Branch(card.FindNode(answer.next)).ToHashSet();
                card.nodes.RemoveAll(removed.Contains);
                answer.next = "";
                selected = card.nodes.IndexOf(parent);
            });
        }
        EditorGUILayout.EndVertical();
    }
}

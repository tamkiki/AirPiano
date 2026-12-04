using DesertBloom;
using UnityEditor;
using UnityEditor.UI;
[CustomEditor(typeof(FlowerVisual)),CanEditMultipleObjects]
public sealed class FlowerVisualEditor:ImageEditor {
    public override void OnInspectorGUI(){
        base.OnInspectorGUI();serializedObject.Update();EditorGUILayout.Space();
        foreach(string name in new[]{"Controller","Part","Note","BloomGrowth","BloomCenterOffset","FeedbackTintStrength","TargetColor","CorrectColor","WrongColor"})
            EditorGUILayout.PropertyField(serializedObject.FindProperty(name));
        serializedObject.ApplyModifiedProperties();
    }
}

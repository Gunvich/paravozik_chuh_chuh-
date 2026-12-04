#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(VehicleModelBinder))]
public class VehicleModelBinderEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        VehicleModelBinder binder = (VehicleModelBinder)target;

        EditorGUILayout.Space(10);
        EditorGUILayout.HelpBox(
            "Коли буде готова 3D-модель машини:\n" +
            "1. Перетягніть її префаб/FBX у поле 'Custom Model Prefab'.\n" +
            "2. Натисніть 'Застосувати 3D-модель' — заглушка приховається, а колеса (Wheel_FL, Wheel_FR, Wheel_RL, Wheel_RR) прив'яжуться автоматично.",
            MessageType.Info
        );

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Застосувати 3D-модель", GUILayout.Height(28)))
        {
            Undo.RecordObject(binder, "Apply Custom Vehicle Model");
            binder.ApplyCustomModel();
            EditorUtility.SetDirty(binder);
        }

        if (GUILayout.Button("Повернути заглушку", GUILayout.Height(28)))
        {
            Undo.RecordObject(binder, "Restore Vehicle Placeholder");
            binder.RestorePlaceholderModel();
            EditorUtility.SetDirty(binder);
        }
        EditorGUILayout.EndHorizontal();
    }
}
#endif

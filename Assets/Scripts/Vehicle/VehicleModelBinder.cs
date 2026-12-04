using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Компонент для швидкої заміни тимчасової заглушки на фінальну 3D-модель транспорту.
/// Щоб підключити модель:
/// 1) Перетягніть префаб/FBX машини в поле Custom Model Prefab (або покладіть вручну в ModelRoot).
/// 2) За потреби вкажіть меші коліс, керма та фар — або назвіть колеса Wheel_FL, Wheel_FR, Wheel_RL, Wheel_RR для автоприв'язки.
/// </summary>
public class VehicleModelBinder : MonoBehaviour
{
    [Header("Посилання контролера")]
    [SerializeField] private VehicleController vehicleController;
    [SerializeField] private VehicleSeatInteraction seatInteraction;

    [Header("Контейнер моделі та заглушка")]
    [Tooltip("Порожній об'єкт, всередину якого поміщається 3D-модель машини")]
    [SerializeField] private Transform modelRoot;
    [Tooltip("Тимчасова модель із примітивів (приховується автоматично, коли з'явиться реальна модель)")]
    [SerializeField] private GameObject placeholderModel;

    [Header("Підключення готової 3D-моделі")]
    [Tooltip("Перетягніть сюди майбутній префаб або FBX машини")]
    [SerializeField] private GameObject customModelPrefab;
    [SerializeField] private Vector3 customModelPositionOffset = Vector3.zero;
    [SerializeField] private Vector3 customModelRotationOffset = Vector3.zero;
    [SerializeField] private Vector3 customModelScale = Vector3.one;
    [Tooltip("Автоматично шукати меші коліс всередині 3D-моделі за іменами (Wheel_FL / FrontLeft тощо)")]
    [SerializeField] private bool autoBindWheelsByName = true;
    [Tooltip("Поправка повороту мешів коліс вашої 3D-моделі (зазвичай 0, 0, 0)")]
    [SerializeField] private Vector3 customWheelRotationOffset = Vector3.zero;

    [Header("Ручна прив'язка коліс (якщо модель уже на сцені або імена нестандартні)")]
    [SerializeField] private Transform frontLeftWheelMesh;
    [SerializeField] private Transform frontRightWheelMesh;
    [SerializeField] private Transform rearLeftWheelMesh;
    [SerializeField] private Transform rearRightWheelMesh;

    [Header("Опціональні елементи 3D-моделі")]
    [Tooltip("Меш керма — буде повертатися під час керування")]
    [SerializeField] private Transform steeringWheelMesh;
    [SerializeField] private Vector3 steeringWheelLocalAxis = Vector3.forward;
    [SerializeField] private float steeringWheelMaxAngle = 360f;
    [Tooltip("Точка посадки водія всередині нової моделі (якщо вказана, замінить стандартну)")]
    [SerializeField] private Transform customDriverSeatPoint;

    [Header("Фари та стоп-сигнали")]
    [SerializeField] private Light[] headlights;
    [SerializeField] private Light[] brakeLights;
    [SerializeField] private Renderer[] brakeLightRenderers;
    [SerializeField] private Color brakeEmissionColor = new Color(2.5f, 0.08f, 0.05f, 1f);
    [SerializeField] private Color idleTailEmissionColor = new Color(0.25f, 0.02f, 0.02f, 1f);
    [SerializeField] private KeyCode headlightsToggleKey = KeyCode.L;

    [SerializeField, HideInInspector] private GameObject spawnedCustomModel;
    private Quaternion steeringWheelInitialLocalRot;
    private bool hasSteeringWheelInitialRot;
    private bool headlightsEnabled = true;
    private bool lastBrakingVisualState;
    private bool brakeVisualInitialized;

    public bool HeadlightsEnabled => headlightsEnabled;

    private void Awake()
    {
        if (vehicleController == null)
            vehicleController = GetComponent<VehicleController>();
        if (seatInteraction == null)
            seatInteraction = GetComponent<VehicleSeatInteraction>();

        if (customModelPrefab != null && spawnedCustomModel == null)
        {
            ApplyCustomModel();
        }
        else if (HasManualWheelBindings())
        {
            BindManualWheelMeshes();
        }

        CacheSteeringWheelRotation();
        SetHeadlights(headlightsEnabled);
    }

    private void Update()
    {
        if (vehicleController == null) return;

        UpdateSteeringWheelVisual();
        UpdateBrakeLightsVisual();

        if (vehicleController.IsOccupied && WasHeadlightsKeyPressed())
        {
            SetHeadlights(!headlightsEnabled);
        }
    }

    /// <summary>
    /// Підключає customModelPrefab, приховує заглушку та прив'язує колеса.
    /// Можна викликати як у рантаймі, так і прямо в Інспекторі через кнопку / ContextMenu.
    /// </summary>
    [ContextMenu("Застосувати 3D-модель")]
    public void ApplyCustomModel()
    {
        if (vehicleController == null)
            vehicleController = GetComponent<VehicleController>();

        if (modelRoot == null)
            modelRoot = transform;

        if (customModelPrefab != null)
        {
            ClearSpawnedCustomModel();

            spawnedCustomModel = Instantiate(customModelPrefab, modelRoot);
            spawnedCustomModel.name = customModelPrefab.name;
            spawnedCustomModel.transform.localPosition = customModelPositionOffset;
            spawnedCustomModel.transform.localRotation = Quaternion.Euler(customModelRotationOffset);
            spawnedCustomModel.transform.localScale = customModelScale;

            if (placeholderModel != null)
                placeholderModel.SetActive(false);

            if (autoBindWheelsByName)
            {
                TryAutoBindFromHierarchy(spawnedCustomModel.transform);
            }
        }
        else if (HasManualWheelBindings())
        {
            if (placeholderModel != null)
                placeholderModel.SetActive(false);
        }

        BindManualWheelMeshes();

        if (customDriverSeatPoint != null && seatInteraction != null)
        {
            seatInteraction.SetDriverSeatPoint(customDriverSeatPoint);
        }

        CacheSteeringWheelRotation();
    }

    /// <summary>
    /// Повертає тимчасову заглушку та видаляє створений екземпляр customModelPrefab.
    /// </summary>
    [ContextMenu("Повернути заглушку")]
    public void RestorePlaceholderModel()
    {
        ClearSpawnedCustomModel();

        if (placeholderModel != null)
        {
            placeholderModel.SetActive(true);
            TryAutoBindFromHierarchy(placeholderModel.transform, new Vector3(0f, 0f, 90f));
        }
    }

    public void SetHeadlights(bool enabled)
    {
        headlightsEnabled = enabled;
        if (headlights == null) return;

        foreach (Light headlight in headlights)
        {
            if (headlight != null)
                headlight.enabled = enabled;
        }
    }

    private void ClearSpawnedCustomModel()
    {
        if (spawnedCustomModel == null) return;

        if (Application.isPlaying)
            Destroy(spawnedCustomModel);
        else
            DestroyImmediate(spawnedCustomModel);

        spawnedCustomModel = null;
    }

    private bool HasManualWheelBindings()
    {
        return frontLeftWheelMesh != null ||
               frontRightWheelMesh != null ||
               rearLeftWheelMesh != null ||
               rearRightWheelMesh != null;
    }

    private void BindManualWheelMeshes()
    {
        if (vehicleController == null) return;

        if (frontLeftWheelMesh != null)
            vehicleController.SetWheelVisual(0, frontLeftWheelMesh, customWheelRotationOffset);
        if (frontRightWheelMesh != null)
            vehicleController.SetWheelVisual(1, frontRightWheelMesh, customWheelRotationOffset);
        if (rearLeftWheelMesh != null)
            vehicleController.SetWheelVisual(2, rearLeftWheelMesh, customWheelRotationOffset);
        if (rearRightWheelMesh != null)
            vehicleController.SetWheelVisual(3, rearRightWheelMesh, customWheelRotationOffset);
    }

    private void TryAutoBindFromHierarchy(Transform root, Vector3? rotationOverride = null)
    {
        if (root == null || vehicleController == null) return;

        Vector3 offset = rotationOverride ?? customWheelRotationOffset;
        Transform[] children = root.GetComponentsInChildren<Transform>(true);

        foreach (Transform child in children)
        {
            string n = child.name.ToLowerInvariant();

            if (MatchesWheelName(n, "fl", "frontleft", "front_left", "lf"))
            {
                if (frontLeftWheelMesh == null || rotationOverride.HasValue)
                    vehicleController.SetWheelVisual(0, child, offset);
            }
            else if (MatchesWheelName(n, "fr", "frontright", "front_right", "rf"))
            {
                if (frontRightWheelMesh == null || rotationOverride.HasValue)
                    vehicleController.SetWheelVisual(1, child, offset);
            }
            else if (MatchesWheelName(n, "rl", "rearleft", "rear_left", "backleft", "back_left", "bl"))
            {
                if (rearLeftWheelMesh == null || rotationOverride.HasValue)
                    vehicleController.SetWheelVisual(2, child, offset);
            }
            else if (MatchesWheelName(n, "rr", "rearright", "rear_right", "backright", "back_right", "br"))
            {
                if (rearRightWheelMesh == null || rotationOverride.HasValue)
                    vehicleController.SetWheelVisual(3, child, offset);
            }
            else if (steeringWheelMesh == null && (n.Contains("steering") || n.Contains("kermo") || n.Contains("rul")))
            {
                steeringWheelMesh = child;
            }
        }
    }

    private bool MatchesWheelName(string lowerName, params string[] tokens)
    {
        if (!lowerName.Contains("wheel") && !lowerName.Contains("tire") && !lowerName.Contains("koleso"))
            return false;

        foreach (string token in tokens)
        {
            if (lowerName.Contains(token))
                return true;
        }
        return false;
    }

    private void CacheSteeringWheelRotation()
    {
        if (steeringWheelMesh != null)
        {
            steeringWheelInitialLocalRot = steeringWheelMesh.localRotation;
            hasSteeringWheelInitialRot = true;
        }
    }

    private void UpdateSteeringWheelVisual()
    {
        if (steeringWheelMesh == null || !hasSteeringWheelInitialRot) return;

        float angle = -vehicleController.NormalizedSteer * steeringWheelMaxAngle;
        steeringWheelMesh.localRotation = steeringWheelInitialLocalRot * Quaternion.AngleAxis(angle, steeringWheelLocalAxis.normalized);
    }

    private void UpdateBrakeLightsVisual()
    {
        bool braking = vehicleController.IsOccupied && (vehicleController.IsBraking || vehicleController.IsReversing);
        if (brakeVisualInitialized && braking == lastBrakingVisualState)
            return;

        brakeVisualInitialized = true;
        lastBrakingVisualState = braking;

        if (brakeLights != null)
        {
            foreach (Light lightComp in brakeLights)
            {
                if (lightComp != null)
                    lightComp.enabled = braking;
            }
        }

        if (brakeLightRenderers != null)
        {
            Color targetColor = braking ? brakeEmissionColor : idleTailEmissionColor;
            foreach (Renderer rend in brakeLightRenderers)
            {
                if (rend == null || rend.material == null) continue;
                if (rend.material.HasProperty("_EmissionColor"))
                {
                    rend.material.EnableKeyword("_EMISSION");
                    rend.material.SetColor("_EmissionColor", targetColor);
                }
            }
        }
    }

    private bool WasHeadlightsKeyPressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && headlightsToggleKey == KeyCode.L)
            return keyboard.lKey.wasPressedThisFrame;

        return Input.GetKeyDown(headlightsToggleKey);
    }
}

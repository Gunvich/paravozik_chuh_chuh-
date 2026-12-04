using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Посадка та вихід гравця з транспорту по клавіші F.
/// Працює як при підході до машини (у радіусі enterDistance), так і через систему IInteractable.
/// </summary>
public class VehicleSeatInteraction : MonoBehaviour, IInteractable
{
    [Header("Основні посилання")]
    [SerializeField] private VehicleController vehicleController;
    [SerializeField] private VehicleCameraController cameraController;

    [Header("Точки посадки та виходу")]
    [SerializeField] private Transform driverSeatPoint;
    [SerializeField] private Transform exitPointLeft;
    [SerializeField] private Transform exitPointRight;
    [SerializeField] private Transform exitPointTop;

    [Header("Налаштування взаємодії")]
    [SerializeField] private KeyCode interactKey = KeyCode.F;
    [SerializeField] private float enterDistance = 3.5f;
    [SerializeField] private float enterExitCooldown = 0.25f;
    [SerializeField] private string enterPrompt = "[F] Сісти в машину";
    [SerializeField] private bool hidePlayerRenderersWhileDriving = true;

    [Header("Підказки на екрані (HUD-заглушка)")]
    [SerializeField] private bool showOnScreenHints = true;

    private GameObject currentDriver;
    private CharacterController driverCharacterController;
    private PlayerMovement driverMovement;
    private PlayerInteractor driverInteractor;
    private TriggerLocalSpace driverLocalSpace;
    private MouseLook driverMouseLook;
    private Camera driverCamera;
    private Renderer[] driverRenderers;
    private bool[] driverRendererStates;
    private Transform driverOriginalParent;

    private GameObject cachedNearbyPlayer;
    private bool isPlayerInRange;
    private float lastToggleTime = -10f;
    private GUIStyle hudBoxStyle;

    public bool HasDriver => currentDriver != null;

    private void Awake()
    {
        if (vehicleController == null)
            vehicleController = GetComponent<VehicleController>();
        if (cameraController == null)
            cameraController = GetComponent<VehicleCameraController>();
    }

    private void Update()
    {
        if (HasDriver)
        {
            isPlayerInRange = false;
            if (CanToggleNow() && WasInteractKeyPressed())
            {
                ExitVehicle();
            }
            return;
        }

        UpdateNearbyPlayerState();

        if (isPlayerInRange && CanToggleNow() && WasInteractKeyPressed())
        {
            EnterVehicle(cachedNearbyPlayer);
        }
    }

    public void SetDriverSeatPoint(Transform newSeatPoint)
    {
        if (newSeatPoint != null)
            driverSeatPoint = newSeatPoint;
    }

    // --- Підтримка IInteractable (для PlayerInteractor) ---
    public void Interact()
    {
        if (!CanToggleNow()) return;

        if (HasDriver)
        {
            ExitVehicle();
        }
        else
        {
            GameObject player = FindPlayerObject();
            if (player != null)
                EnterVehicle(player);
        }
    }

    public void StopInteract() { }

    public KeyCode GetKey() => interactKey;

    public string GetInteractPrompt() => HasDriver ? "" : enterPrompt;

    public void EnterVehicle(GameObject player)
    {
        if (player == null || HasDriver) return;

        lastToggleTime = Time.time;
        currentDriver = player;
        driverOriginalParent = player.transform.parent;

        driverCharacterController = player.GetComponent<CharacterController>();
        driverMovement = player.GetComponent<PlayerMovement>();
        driverInteractor = player.GetComponent<PlayerInteractor>();
        driverLocalSpace = player.GetComponent<TriggerLocalSpace>();
        driverCamera = player.GetComponentInChildren<Camera>(true);
        if (driverCamera == null)
            driverCamera = Camera.main;
        driverMouseLook = driverCamera != null
            ? driverCamera.GetComponent<MouseLook>()
            : player.GetComponentInChildren<MouseLook>(true);

        if (driverLocalSpace != null)
        {
            driverLocalSpace.isClimbingOrInteracting = true;
            driverLocalSpace.enabled = false;
        }
        if (driverMovement != null)
            driverMovement.enabled = false;
        if (driverInteractor != null)
            driverInteractor.enabled = false;
        if (driverCharacterController != null)
            driverCharacterController.enabled = false;

        if (hidePlayerRenderersWhileDriving)
        {
            driverRenderers = player.GetComponentsInChildren<Renderer>(true);
            driverRendererStates = new bool[driverRenderers.Length];
            for (int i = 0; i < driverRenderers.Length; i++)
            {
                driverRendererStates[i] = driverRenderers[i].enabled;
                driverRenderers[i].enabled = false;
            }
        }

        Transform seat = driverSeatPoint != null ? driverSeatPoint : transform;
        player.transform.SetParent(seat, false);
        player.transform.localPosition = Vector3.zero;
        player.transform.localRotation = Quaternion.identity;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (vehicleController != null)
            vehicleController.SetDriverActive(true);

        if (cameraController != null && driverCamera != null)
            cameraController.AttachCamera(driverCamera, driverMouseLook);
    }

    public void ExitVehicle()
    {
        if (!HasDriver) return;

        lastToggleTime = Time.time;

        if (vehicleController != null)
            vehicleController.SetDriverActive(false);

        if (cameraController != null)
            cameraController.DetachCamera();

        Vector3 exitPosition = GetSafeExitPosition();

        currentDriver.transform.SetParent(driverOriginalParent, true);
        currentDriver.transform.position = exitPosition;
        currentDriver.transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        if (hidePlayerRenderersWhileDriving && driverRenderers != null)
        {
            for (int i = 0; i < driverRenderers.Length; i++)
            {
                if (driverRenderers[i] != null)
                    driverRenderers[i].enabled = driverRendererStates[i];
            }
        }

        if (driverCharacterController != null)
            driverCharacterController.enabled = true;
        if (driverMovement != null)
            driverMovement.enabled = true;
        if (driverInteractor != null)
            driverInteractor.enabled = true;
        if (driverLocalSpace != null)
        {
            driverLocalSpace.isClimbingOrInteracting = false;
            driverLocalSpace.enabled = true;
        }
        if (driverMouseLook != null)
        {
            driverMouseLook.enabled = true;
            driverMouseLook.isRotation = true;
            driverMouseLook.SyncRotations();
        }

        currentDriver = null;
        driverCharacterController = null;
        driverMovement = null;
        driverInteractor = null;
        driverLocalSpace = null;
        driverMouseLook = null;
        driverCamera = null;
        driverRenderers = null;
        driverRendererStates = null;
        driverOriginalParent = null;
    }

    private Vector3 GetSafeExitPosition()
    {
        Transform[] candidates = new[] { exitPointLeft, exitPointRight, exitPointTop };

        foreach (Transform candidate in candidates)
        {
            if (candidate == null) continue;
            Vector3 pos = candidate.position;
            if (IsExitPositionClear(pos))
                return AdjustToGround(pos);
        }

        // Резервна точка: ліворуч від машини
        Vector3 fallback = transform.position - transform.right * 2.2f + Vector3.up * 1.0f;
        return AdjustToGround(fallback);
    }

    private bool IsExitPositionClear(Vector3 worldPos)
    {
        Vector3 p1 = worldPos + Vector3.up * 0.35f;
        Vector3 p2 = worldPos + Vector3.up * 1.45f;
        Collider[] overlaps = Physics.OverlapCapsule(p1, p2, 0.32f, ~0, QueryTriggerInteraction.Ignore);

        foreach (Collider col in overlaps)
        {
            if (col.transform.IsChildOf(transform) || col.transform == transform)
                continue;
            if (currentDriver != null && (col.transform.IsChildOf(currentDriver.transform) || col.transform == currentDriver.transform))
                continue;
            return false;
        }
        return true;
    }

    private Vector3 AdjustToGround(Vector3 pos)
    {
        Vector3 rayOrigin = pos + Vector3.up * 1.5f;
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(transform) && hit.transform != transform)
            {
                return hit.point + Vector3.up * 1.0f;
            }
        }
        return pos + Vector3.up * 0.5f;
    }

    private void UpdateNearbyPlayerState()
    {
        if (cachedNearbyPlayer == null)
            cachedNearbyPlayer = FindPlayerObject();

        if (cachedNearbyPlayer == null)
        {
            isPlayerInRange = false;
            return;
        }

        float dist = Vector3.Distance(cachedNearbyPlayer.transform.position, transform.position);
        isPlayerInRange = dist <= enterDistance;
    }

    private GameObject FindPlayerObject()
    {
        GameObject tagged = GameObject.FindGameObjectWithTag("Player");
        if (tagged != null) return tagged;

        PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
        return pm != null ? pm.gameObject : null;
    }

    private bool CanToggleNow()
    {
        return Time.time - lastToggleTime >= enterExitCooldown;
    }

    private bool WasInteractKeyPressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && interactKey == KeyCode.F)
            return keyboard.fKey.wasPressedThisFrame;

        return Input.GetKeyDown(interactKey);
    }

    private void OnGUI()
    {
        if (!showOnScreenHints) return;

        if (hudBoxStyle == null)
        {
            hudBoxStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
        }

        if (!HasDriver && isPlayerInRange)
        {
            float width = 240f;
            float height = 36f;
            Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 95f, width, height);
            GUI.Box(rect, enterPrompt, hudBoxStyle);
        }
        else if (HasDriver && vehicleController != null)
        {
            int speed = Mathf.RoundToInt(vehicleController.CurrentSpeedKmh);
            string camName = cameraController != null && cameraController.CurrentMode == VehicleCameraController.CameraMode.FirstPerson
                ? "1-ша особа"
                : "3-тя особа";

            string text = $"{speed} км/год  |  Камера: {camName} [V]  |  Ручник [Space]  |  Фари [L]  |  Вийти [F]";
            float width = 640f;
            float height = 36f;
            Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 52f, width, height);
            GUI.Box(rect, text, hudBoxStyle);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, enterDistance);

        if (exitPointLeft != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(exitPointLeft.position, 0.3f);
        }
        if (exitPointRight != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(exitPointRight.position, 0.3f);
        }
    }
}

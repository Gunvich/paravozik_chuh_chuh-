using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Камера транспорту з перемиканням режимів:
/// 3-тя особа (вид ззаду з оглядом мишкою та колізією) <-> 1-ша особа (із салону) по клавіші V.
/// Перехоплює наявну камеру гравця та акуратно повертає її при виході з машини.
/// </summary>
public class VehicleCameraController : MonoBehaviour
{
    public enum CameraMode
    {
        ThirdPerson = 0,
        FirstPerson = 1
    }

    [Header("Режим камери")]
    [SerializeField] private CameraMode currentMode = CameraMode.ThirdPerson;
    [SerializeField] private KeyCode switchCameraKey = KeyCode.V;

    [Header("Точки камери на машині")]
    [Tooltip("Центр обертання камери від 3-ї особи (зазвичай центр даху/кузова)")]
    [SerializeField] private Transform thirdPersonPivot;
    [Tooltip("Точка очей водія всередині салону для виду від 1-ї особи")]
    [SerializeField] private Transform firstPersonCameraPoint;

    [Header("Налаштування 3-ї особи")]
    [SerializeField] private float thirdPersonDistance = 6.2f;
    [SerializeField] private float thirdPersonHeight = 1.4f;
    [SerializeField] private float defaultPitch = 14f;
    [SerializeField] private float minPitch = -5f;
    [SerializeField] private float maxPitch = 65f;
    [SerializeField] private float mouseSensitivity = 0.18f;
    [SerializeField] private float followSmoothSpeed = 12f;
    [SerializeField] private float autoRecenterDelay = 2.0f;
    [SerializeField] private float autoRecenterSpeed = 3.5f;
    [SerializeField] private float collisionRadius = 0.25f;
    [SerializeField] private LayerMask cameraCollisionLayers = ~0;

    [Header("Налаштування 1-ї особи (із салону)")]
    [SerializeField] private float firstPersonMinPitch = -40f;
    [SerializeField] private float firstPersonMaxPitch = 55f;
    [SerializeField] private float firstPersonMinYaw = -100f;
    [SerializeField] private float firstPersonMaxYaw = 100f;

    [Header("Посилання")]
    [SerializeField] private VehicleController vehicleController;

    private Camera activeCamera;
    private MouseLook cachedMouseLook;
    private Transform originalCameraParent;
    private Vector3 originalCameraLocalPos;
    private Quaternion originalCameraLocalRot;
    private bool isAttached;

    private float orbitYaw;
    private float orbitPitch;
    private float timeSinceMouseMove;

    private float fpYaw;
    private float fpPitch;

    public CameraMode CurrentMode => currentMode;
    public bool IsAttached => isAttached;

    private void Awake()
    {
        if (vehicleController == null)
            vehicleController = GetComponent<VehicleController>();
    }

    public void AttachCamera(Camera playerCamera, MouseLook playerMouseLook)
    {
        if (playerCamera == null) return;

        activeCamera = playerCamera;
        cachedMouseLook = playerMouseLook;

        originalCameraParent = activeCamera.transform.parent;
        originalCameraLocalPos = activeCamera.transform.localPosition;
        originalCameraLocalRot = activeCamera.transform.localRotation;

        if (cachedMouseLook != null)
        {
            cachedMouseLook.isRotation = false;
            cachedMouseLook.enabled = false;
        }

        // Відкріплюємо камеру від гравця, щоб плавно керувати нею у світових координатах (або із салону)
        activeCamera.transform.SetParent(null, true);

        orbitYaw = transform.eulerAngles.y;
        orbitPitch = defaultPitch;
        fpYaw = 0f;
        fpPitch = 0f;
        timeSinceMouseMove = autoRecenterDelay;
        isAttached = true;

        ApplyCameraModeImmediate();
    }

    public void DetachCamera()
    {
        if (!isAttached || activeCamera == null) return;

        isAttached = false;

        activeCamera.transform.SetParent(originalCameraParent, false);
        activeCamera.transform.localPosition = originalCameraLocalPos;
        activeCamera.transform.localRotation = originalCameraLocalRot;

        if (cachedMouseLook != null)
        {
            cachedMouseLook.enabled = true;
            cachedMouseLook.isRotation = true;
            cachedMouseLook.SyncRotations();
        }

        activeCamera = null;
        cachedMouseLook = null;
    }

    public void SetCameraMode(CameraMode mode)
    {
        currentMode = mode;
        if (isAttached)
        {
            if (currentMode == CameraMode.FirstPerson)
            {
                fpYaw = 0f;
                fpPitch = 0f;
            }
            else
            {
                orbitYaw = transform.eulerAngles.y;
                orbitPitch = defaultPitch;
                timeSinceMouseMove = autoRecenterDelay;
            }

            ApplyCameraModeImmediate();
        }
    }

    public void ToggleCameraMode()
    {
        SetCameraMode(currentMode == CameraMode.ThirdPerson
            ? CameraMode.FirstPerson
            : CameraMode.ThirdPerson);
    }

    private void Update()
    {
        if (!isAttached || activeCamera == null) return;

        if (WasSwitchKeyPressed())
        {
            ToggleCameraMode();
        }
    }

    private void LateUpdate()
    {
        if (!isAttached || activeCamera == null) return;

        Vector2 mouseDelta = ReadMouseDelta();

        if (currentMode == CameraMode.ThirdPerson)
        {
            UpdateThirdPersonCamera(mouseDelta);
        }
        else
        {
            UpdateFirstPersonCamera(mouseDelta);
        }
    }

    private void UpdateThirdPersonCamera(Vector2 mouseDelta)
    {
        if (mouseDelta.sqrMagnitude > 0.01f)
        {
            orbitYaw += mouseDelta.x * mouseSensitivity;
            orbitPitch = Mathf.Clamp(orbitPitch - mouseDelta.y * mouseSensitivity, minPitch, maxPitch);
            timeSinceMouseMove = 0f;
        }
        else
        {
            timeSinceMouseMove += Time.deltaTime;
            bool isMoving = vehicleController != null && vehicleController.CurrentSpeedKmh > 2.5f;
            if (timeSinceMouseMove >= autoRecenterDelay && isMoving)
            {
                float targetYaw = vehicleController.ForwardSpeedMs < -1.5f
                    ? transform.eulerAngles.y + 180f
                    : transform.eulerAngles.y;

                orbitYaw = Mathf.LerpAngle(orbitYaw, targetYaw, autoRecenterSpeed * Time.deltaTime);
                orbitPitch = Mathf.Lerp(orbitPitch, defaultPitch, autoRecenterSpeed * 0.5f * Time.deltaTime);
            }
        }

        Vector3 pivotPos = thirdPersonPivot != null
            ? thirdPersonPivot.position
            : transform.position + Vector3.up * thirdPersonHeight;

        Quaternion rotation = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
        Vector3 desiredOffset = rotation * new Vector3(0f, 0f, -thirdPersonDistance);
        Vector3 desiredPos = pivotPos + desiredOffset;

        // Перевірка зіткнень камери з оточенням (земля, вагони, стіни), ігноруючи саму машину
        Vector3 dir = desiredPos - pivotPos;
        float dist = dir.magnitude;
        if (dist > 0.05f)
        {
            RaycastHit[] hits = Physics.SphereCastAll(
                pivotPos,
                collisionRadius,
                dir.normalized,
                dist,
                cameraCollisionLayers,
                QueryTriggerInteraction.Ignore
            );

            float closestDist = dist;
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(transform) || hit.transform == transform)
                    continue;
                if (hit.distance < closestDist)
                    closestDist = hit.distance;
            }

            desiredPos = pivotPos + dir.normalized * Mathf.Max(0.8f, closestDist - 0.1f);
        }

        activeCamera.transform.position = Vector3.Lerp(
            activeCamera.transform.position,
            desiredPos,
            1f - Mathf.Exp(-followSmoothSpeed * Time.deltaTime)
        );
        activeCamera.transform.LookAt(pivotPos);
    }

    private void UpdateFirstPersonCamera(Vector2 mouseDelta)
    {
        fpYaw = Mathf.Clamp(fpYaw + mouseDelta.x * mouseSensitivity, firstPersonMinYaw, firstPersonMaxYaw);
        fpPitch = Mathf.Clamp(fpPitch - mouseDelta.y * mouseSensitivity, firstPersonMinPitch, firstPersonMaxPitch);

        Vector3 seatPos = firstPersonCameraPoint != null
            ? firstPersonCameraPoint.position
            : transform.position + transform.up * 1.35f + transform.forward * 0.15f;

        Quaternion baseRot = firstPersonCameraPoint != null
            ? firstPersonCameraPoint.rotation
            : transform.rotation;

        activeCamera.transform.position = seatPos;
        activeCamera.transform.rotation = baseRot * Quaternion.Euler(fpPitch, fpYaw, 0f);
    }

    private void ApplyCameraModeImmediate()
    {
        if (activeCamera == null) return;

        if (currentMode == CameraMode.FirstPerson)
        {
            UpdateFirstPersonCamera(Vector2.zero);
        }
        else
        {
            Vector3 pivotPos = thirdPersonPivot != null
                ? thirdPersonPivot.position
                : transform.position + Vector3.up * thirdPersonHeight;
            Quaternion rotation = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            activeCamera.transform.position = pivotPos + rotation * new Vector3(0f, 0f, -thirdPersonDistance);
            activeCamera.transform.LookAt(pivotPos);
        }
    }

    private Vector2 ReadMouseDelta()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
            return Vector2.zero;

        Mouse mouse = Mouse.current;
        if (mouse != null)
            return mouse.delta.ReadValue();

        return new Vector2(Input.GetAxis("Mouse X") * 15f, Input.GetAxis("Mouse Y") * 15f);
    }

    private bool WasSwitchKeyPressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && switchCameraKey == KeyCode.V)
            return keyboard.vKey.wasPressedThisFrame;

        return Input.GetKeyDown(switchCameraKey);
    }
}

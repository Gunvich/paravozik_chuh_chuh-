using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class VehicleController : MonoBehaviour
{
    [Serializable]
    public class WheelSlot
    {
        public string name = "Wheel";
        public WheelCollider collider;
        public Transform visualMesh;
        public bool isSteering;
        public bool isDrive = true;
        public bool isHandbrake;
        [Tooltip("Корекція повороту 3D-меша колеса (для Cylinder-заглушки: 0, 0, 90; для звичайної FBX-моделі зазвичай 0, 0, 0)")]
        public Vector3 visualRotationOffset = new Vector3(0f, 0f, 90f);
    }

    [Header("Колеса (порядок: FL, FR, RL, RR)")]
    [SerializeField] private WheelSlot[] wheels = new WheelSlot[4];

    [Header("Двигун і гальма")]
    [SerializeField] private float maxMotorTorque = 1800f;
    [SerializeField] private float reverseMotorTorque = 1200f;
    [SerializeField] private float maxBrakeTorque = 3200f;
    [SerializeField] private float handbrakeTorque = 4500f;
    [SerializeField] private float parkBrakeTorque = 2500f;
    [SerializeField] private float maxSpeedKmh = 75f;
    [SerializeField] private float maxReverseSpeedKmh = 25f;

    [Header("Кермове керування")]
    [SerializeField] private float maxSteerAngle = 34f;
    [SerializeField] private float highSpeedSteerAngle = 14f;
    [SerializeField] private float steerSpeed = 7f;

    [Header("Стійкість і фізика")]
    [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, -0.35f, 0.1f);
    [SerializeField] private float antiRollForce = 6000f;
    [SerializeField] private float downforce = 40f;

    [Header("Автоналаштування WheelCollider при старті")]
    [SerializeField] private bool applyWheelPhysicsPresetOnAwake = true;
    [SerializeField] private float wheelMass = 25f;
    [SerializeField] private float wheelRadius = 0.38f;
    [SerializeField] private float suspensionDistance = 0.22f;
    [SerializeField] private float suspensionSpring = 35000f;
    [SerializeField] private float suspensionDamper = 4500f;
    [SerializeField] private float suspensionTargetPosition = 0.5f;
    [SerializeField] private float forwardFrictionStiffness = 1.5f;
    [SerializeField] private float sidewaysFrictionStiffness = 1.6f;
    [SerializeField] private float handbrakeSidewaysStiffness = 0.55f;

    [Header("Стан")]
    [SerializeField] private bool isOccupied = false;

    private Rigidbody rb;
    private float throttleInput;
    private float steerInput;
    private bool handbrakeInput;
    private float currentSteerAngle;
    private bool useExternalInput;

    public bool IsOccupied => isOccupied;
    public float CurrentSpeedMs => rb != null ? GetLinearVelocity().magnitude : 0f;
    public float CurrentSpeedKmh => CurrentSpeedMs * 3.6f;
    public float ForwardSpeedMs => rb != null ? Vector3.Dot(GetLinearVelocity(), transform.forward) : 0f;
    public float ForwardSpeedKmh => ForwardSpeedMs * 3.6f;
    public float ThrottleInput => throttleInput;
    public float SteeringInput => steerInput;
    public float NormalizedSteer => maxSteerAngle > 0.01f ? Mathf.Clamp(currentSteerAngle / maxSteerAngle, -1f, 1f) : 0f;
    public bool IsHandbraking => handbrakeInput;
    public bool IsBraking { get; private set; }
    public bool IsReversing => ForwardSpeedKmh < -1f && throttleInput < -0.05f;
    public WheelSlot[] Wheels => wheels;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass += centerOfMassOffset;

        if (applyWheelPhysicsPresetOnAwake)
        {
            ApplyWheelPhysicsPreset();
        }
    }

    private void Update()
    {
        if (isOccupied && !useExternalInput)
        {
            ReadDriverInput();
        }
        else if (!isOccupied)
        {
            throttleInput = 0f;
            steerInput = 0f;
            handbrakeInput = false;
        }

        UpdateWheelVisuals();
    }

    private void FixedUpdate()
    {
        if (rb == null || wheels == null || wheels.Length == 0) return;

        if (!isOccupied)
        {
            ApplyParkingBrake();
            return;
        }

        ApplySteering();
        ApplyDriveAndBrakes();
        ApplyAntiRollBars();
        ApplyDownforce();
    }

    public void SetDriverActive(bool active)
    {
        isOccupied = active;
        if (!active)
        {
            throttleInput = 0f;
            steerInput = 0f;
            handbrakeInput = false;
            IsBraking = false;
        }
    }

    public void SetExternalInput(float throttle, float steer, bool handbrake)
    {
        useExternalInput = true;
        throttleInput = Mathf.Clamp(throttle, -1f, 1f);
        steerInput = Mathf.Clamp(steer, -1f, 1f);
        handbrakeInput = handbrake;
    }

    public void ClearExternalInput()
    {
        useExternalInput = false;
    }

    /// <summary>
    /// Оновлює візуальний меш колеса (використовується при підключенні нової 3D-моделі).
    /// </summary>
    public void SetWheelVisual(int index, Transform visualMesh, Vector3 rotationOffset)
    {
        if (wheels == null || index < 0 || index >= wheels.Length || wheels[index] == null)
            return;

        wheels[index].visualMesh = visualMesh;
        wheels[index].visualRotationOffset = rotationOffset;
    }

    /// <summary>
    /// Застосовує базові стабільні параметри підвіски та зчеплення до всіх WheelCollider.
    /// </summary>
    [ContextMenu("Застосувати пресет фізики коліс")]
    public void ApplyWheelPhysicsPreset()
    {
        if (wheels == null) return;

        foreach (WheelSlot wheel in wheels)
        {
            if (wheel == null || wheel.collider == null) continue;

            WheelCollider wc = wheel.collider;
            wc.mass = wheelMass;
            wc.radius = wheelRadius;
            wc.wheelDampingRate = 0.25f;
            wc.suspensionDistance = suspensionDistance;
            wc.forceAppPointDistance = 0f;

            JointSpring spring = wc.suspensionSpring;
            spring.spring = suspensionSpring;
            spring.damper = suspensionDamper;
            spring.targetPosition = suspensionTargetPosition;
            wc.suspensionSpring = spring;

            WheelFrictionCurve forward = wc.forwardFriction;
            forward.extremumSlip = 0.4f;
            forward.extremumValue = 1.2f;
            forward.asymptoteSlip = 0.8f;
            forward.asymptoteValue = 0.7f;
            forward.stiffness = forwardFrictionStiffness;
            wc.forwardFriction = forward;

            WheelFrictionCurve sideways = wc.sidewaysFriction;
            sideways.extremumSlip = 0.25f;
            sideways.extremumValue = 1.2f;
            sideways.asymptoteSlip = 0.5f;
            sideways.asymptoteValue = 0.8f;
            sideways.stiffness = sidewaysFrictionStiffness;
            wc.sidewaysFriction = sideways;
        }
    }

    private void ReadDriverInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            float throttle = 0f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) throttle += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) throttle -= 1f;

            float steer = 0f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) steer += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) steer -= 1f;

            throttleInput = throttle;
            steerInput = steer;
            handbrakeInput = keyboard.spaceKey.isPressed;
        }
        else
        {
            throttleInput = Input.GetAxisRaw("Vertical");
            steerInput = Input.GetAxisRaw("Horizontal");
            handbrakeInput = Input.GetKey(KeyCode.Space);
        }
    }

    private void ApplySteering()
    {
        float speedFactor = Mathf.Clamp01(CurrentSpeedKmh / Mathf.Max(1f, maxSpeedKmh));
        float allowedSteerAngle = Mathf.Lerp(maxSteerAngle, highSpeedSteerAngle, speedFactor);
        float targetSteer = steerInput * allowedSteerAngle;

        currentSteerAngle = Mathf.Lerp(currentSteerAngle, targetSteer, steerSpeed * Time.fixedDeltaTime);

        foreach (WheelSlot wheel in wheels)
        {
            if (wheel?.collider == null) continue;
            if (wheel.isSteering)
            {
                wheel.collider.steerAngle = currentSteerAngle;
            }
        }
    }

    private void ApplyDriveAndBrakes()
    {
        float forwardSpeedKmh = ForwardSpeedKmh;
        bool pressingOppositeDirection =
            (throttleInput > 0.05f && forwardSpeedKmh < -1.5f) ||
            (throttleInput < -0.05f && forwardSpeedKmh > 1.5f);

        IsBraking = pressingOppositeDirection || handbrakeInput;

        int driveWheelCount = 0;
        foreach (WheelSlot wheel in wheels)
        {
            if (wheel?.collider != null && wheel.isDrive)
                driveWheelCount++;
        }
        float torqueScale = driveWheelCount > 0 ? (4f / driveWheelCount) * 0.5f : 1f;

        foreach (WheelSlot wheel in wheels)
        {
            if (wheel?.collider == null) continue;

            WheelCollider wc = wheel.collider;
            float motorTorque = 0f;
            float brakeTorque = 0f;

            if (pressingOppositeDirection)
            {
                brakeTorque = maxBrakeTorque;
            }
            else if (Mathf.Abs(throttleInput) > 0.05f && wheel.isDrive)
            {
                if (throttleInput > 0f && forwardSpeedKmh < maxSpeedKmh)
                {
                    float speedLimiter = 1f - Mathf.Clamp01(forwardSpeedKmh / maxSpeedKmh) * 0.65f;
                    motorTorque = throttleInput * maxMotorTorque * speedLimiter * torqueScale;
                }
                else if (throttleInput < 0f && forwardSpeedKmh > -maxReverseSpeedKmh)
                {
                    motorTorque = throttleInput * reverseMotorTorque * torqueScale;
                }
            }
            else if (Mathf.Abs(throttleInput) <= 0.05f && !handbrakeInput)
            {
                // Легке гальмування двигуном, щоб машина плавно зупинялася накатом
                brakeTorque = maxBrakeTorque * 0.08f;
            }

            // Ручне гальмо + занос задньої осі
            if (wheel.isHandbrake)
            {
                WheelFrictionCurve sideways = wc.sidewaysFriction;
                sideways.stiffness = handbrakeInput ? handbrakeSidewaysStiffness : sidewaysFrictionStiffness;
                wc.sidewaysFriction = sideways;

                if (handbrakeInput)
                {
                    motorTorque = 0f;
                    brakeTorque = Mathf.Max(brakeTorque, handbrakeTorque);
                }
            }

            wc.motorTorque = motorTorque;
            wc.brakeTorque = brakeTorque;
        }
    }

    private void ApplyParkingBrake()
    {
        currentSteerAngle = Mathf.Lerp(currentSteerAngle, 0f, steerSpeed * Time.fixedDeltaTime);

        foreach (WheelSlot wheel in wheels)
        {
            if (wheel?.collider == null) continue;

            wheel.collider.motorTorque = 0f;
            wheel.collider.brakeTorque = parkBrakeTorque;
            if (wheel.isSteering)
            {
                wheel.collider.steerAngle = currentSteerAngle;
            }
        }
    }

    private void ApplyAntiRollBars()
    {
        if (wheels.Length >= 2)
            ApplyAntiRollPair(wheels[0]?.collider, wheels[1]?.collider);
        if (wheels.Length >= 4)
            ApplyAntiRollPair(wheels[2]?.collider, wheels[3]?.collider);
    }

    private void ApplyAntiRollPair(WheelCollider leftWheel, WheelCollider rightWheel)
    {
        if (leftWheel == null || rightWheel == null) return;

        float travelLeft = 1f;
        float travelRight = 1f;

        bool groundedLeft = leftWheel.GetGroundHit(out WheelHit hitLeft);
        if (groundedLeft && leftWheel.suspensionDistance > 0.001f)
        {
            travelLeft = (-leftWheel.transform.InverseTransformPoint(hitLeft.point).y - leftWheel.radius) / leftWheel.suspensionDistance;
        }

        bool groundedRight = rightWheel.GetGroundHit(out WheelHit hitRight);
        if (groundedRight && rightWheel.suspensionDistance > 0.001f)
        {
            travelRight = (-rightWheel.transform.InverseTransformPoint(hitRight.point).y - rightWheel.radius) / rightWheel.suspensionDistance;
        }

        float force = (travelLeft - travelRight) * antiRollForce;

        if (groundedLeft)
            rb.AddForceAtPosition(leftWheel.transform.up * -force, leftWheel.transform.position);
        if (groundedRight)
            rb.AddForceAtPosition(rightWheel.transform.up * force, rightWheel.transform.position);
    }

    private void ApplyDownforce()
    {
        float speed = CurrentSpeedMs;
        if (speed > 1f)
        {
            rb.AddForce(-transform.up * downforce * speed);
        }
    }

    private void UpdateWheelVisuals()
    {
        if (wheels == null) return;

        foreach (WheelSlot wheel in wheels)
        {
            if (wheel == null || wheel.collider == null || wheel.visualMesh == null)
                continue;

            wheel.collider.GetWorldPose(out Vector3 pos, out Quaternion rot);
            wheel.visualMesh.position = pos;
            wheel.visualMesh.rotation = rot * Quaternion.Euler(wheel.visualRotationOffset);
        }
    }

    private Vector3 GetLinearVelocity()
    {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity;
#else
        return rb.velocity;
#endif
    }
}

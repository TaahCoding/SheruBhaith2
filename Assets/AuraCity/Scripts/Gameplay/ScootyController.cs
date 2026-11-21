using System;
using UnityEngine;
using AuraCity.Core;

namespace AuraCity.Gameplay
{
    /// <summary>
    /// Arcade pink scooty controller tuned for responsive mobile & keyboard driving,
    /// predictable steering, visible leaning, satisfying drift with clean-exit rewards,
    /// ramp landing detection, near-miss sensing, and automatic stuck/flip recovery.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ScootyController : MonoBehaviour
    {
        [Header("Speed & Steering")]
        public float maxSpeed = 20.5f;
        public float acceleration = 18f;
        public float brakeDeceleration = 26f;
        public float coastDeceleration = 6.5f;
        public float steerSpeed = 115f;
        public float driftSteerMultiplier = 1.42f;
        public float driftLateralGrip = 2.6f;
        public float normalLateralGrip = 9.0f;

        [Header("Drift Rules")]
        public float minDriftSpeed = 9.0f;
        public float minDriftSteerInput = 0.25f;
        public float minRewardableDriftTime = 0.75f;
        public float driftExitBoost = 3.2f;

        [Header("Visuals")]
        public Transform chassisVisual;
        public Transform handlebarVisual;
        public Transform frontWheel;
        public Transform rearWheel;
        public GameObject mountedSheruVisual;
        public GameObject deliveryCrateVisual;
        public ParticleSystem driftSmokeParticles;
        public float maxLeanAngle = 22f;
        public float driftExtraLean = 10f;

        [Header("Airborne & Ramp")]
        public float groundCheckDistance = 0.85f;
        public LayerMask groundLayers = ~0;
        public float minAirTimeForRampAward = 0.42f;

        [Header("Near Miss & Recovery")]
        public float nearMissRadius = 3.2f;
        public float minNearMissSpeed = 8.5f;
        public float stuckSpeedThreshold = 1.4f;
        public float stuckRecoveryDelay = 2.4f;
        public float flipAngleThreshold = 62f;
        public float flipRecoveryDelay = 1.35f;

        public bool DrivingEnabled { get; set; }
        public bool AutoAccelerateActive { get; set; }
        public bool IsDrifting { get; private set; }
        public bool IsGrounded { get; private set; }
        public float CurrentSpeed { get; private set; }
        public float NormalizedSpeed => Mathf.Clamp01(CurrentSpeed / Mathf.Max(1f, maxSpeed));

        // Gameplay events consumed by AuraScoringSystem & GameManager
        public event Action<float> OnCleanDriftExit;
        public event Action<HazardObject> OnNearMiss;
        public event Action OnCleanRampLanding;
        public event Action<HazardObject> OnHardCollision;
        public event Action OnRecoveredFromStuckOrFlip;

        private Rigidbody _rb;
        private float _driftTimer;
        private float _driftDirection;
        private float _airTime;
        private bool _wasAirborne;
        private bool _launchedOffRamp;
        private float _puddleSlowTimer;
        private float _stuckTimer;
        private float _flipTimer;
        private float _collisionCooldown;
        private float _currentLean;
        private CheckpointTracker _checkpointTracker;
        private readonly Collider[] _nearMissBuffer = new Collider[12];

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.centerOfMass = new Vector3(0f, -0.35f, 0f);
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            _checkpointTracker = GetComponent<CheckpointTracker>();
        }

        public void SetMountedVisuals(bool sheruMounted, bool carryingCrate)
        {
            if (mountedSheruVisual != null) mountedSheruVisual.SetActive(sheruMounted);
            if (deliveryCrateVisual != null) deliveryCrateVisual.SetActive(carryingCrate);
        }

        public void ResetScooty(Vector3 position, Quaternion rotation, bool sheruMounted)
        {
            SetVelocity(Vector3.zero);
            _rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position, rotation);
            IsDrifting = false;
            _driftTimer = 0f;
            _airTime = 0f;
            _wasAirborne = false;
            _launchedOffRamp = false;
            _puddleSlowTimer = 0f;
            _stuckTimer = 0f;
            _flipTimer = 0f;
            _collisionCooldown = 0f;
            _currentLean = 0f;
            SetMountedVisuals(sheruMounted, false);
            if (driftSmokeParticles != null) driftSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void FixedUpdate()
        {
            UpdateGroundCheck();
            if (_collisionCooldown > 0f) _collisionCooldown -= Time.fixedDeltaTime;
            if (_puddleSlowTimer > 0f) _puddleSlowTimer -= Time.fixedDeltaTime;

            if (!DrivingEnabled)
            {
                Vector3 vel = GetVelocity();
                vel.x = Mathf.Lerp(vel.x, 0f, 8f * Time.fixedDeltaTime);
                vel.z = Mathf.Lerp(vel.z, 0f, 8f * Time.fixedDeltaTime);
                SetVelocity(vel);
                CurrentSpeed = new Vector3(vel.x, 0f, vel.z).magnitude;
                UpdateVisuals(0f);
                if (AuraAudioManager.Instance != null)
                    AuraAudioManager.Instance.SetEngineState(false, 0f, false);
                return;
            }

            var input = AuraCityInputReader.Instance;
            float steerInput = input != null ? input.Steer : 0f;
            bool brake = input != null && input.BrakeHeld;
            bool accel = (input != null && input.AccelerateHeld) || (AutoAccelerateActive && !brake);
            bool driftBtn = input != null && input.DriftHeld;

            Vector3 velocity = GetVelocity();
            Vector3 flatVel = new Vector3(velocity.x, 0f, velocity.z);
            float forwardSpeed = Vector3.Dot(flatVel, transform.forward);
            CurrentSpeed = flatVel.magnitude;

            // Drift state machine: requires sufficient speed AND turning input
            bool canStartDrift = IsGrounded && driftBtn && forwardSpeed >= minDriftSpeed && Mathf.Abs(steerInput) >= minDriftSteerInput;
            bool canContinueDrift = IsDrifting && IsGrounded && driftBtn && forwardSpeed >= minDriftSpeed * 0.72f;

            if (!IsDrifting && canStartDrift)
            {
                IsDrifting = true;
                _driftTimer = 0f;
                _driftDirection = Mathf.Sign(steerInput);
                if (driftSmokeParticles != null) driftSmokeParticles.Play();
            }
            else if (IsDrifting && !canContinueDrift)
            {
                bool cleanExit = _driftTimer >= minRewardableDriftTime && _collisionCooldown <= 0f && IsGrounded;
                float heldDuration = _driftTimer;
                IsDrifting = false;
                _driftTimer = 0f;
                if (driftSmokeParticles != null) driftSmokeParticles.Stop();

                if (cleanExit)
                {
                    // Controlled drift exit speed kick + Aura/Power reward
                    Vector3 boostVel = GetVelocity() + transform.forward * driftExitBoost;
                    SetVelocity(boostVel);
                    OnCleanDriftExit?.Invoke(heldDuration);
                }
            }

            if (IsDrifting)
            {
                _driftTimer += Time.fixedDeltaTime;
            }

            // Steering
            float speedFactor = Mathf.Clamp01(CurrentSpeed / 6f);
            float effectiveSteerRate = steerSpeed * (IsDrifting ? driftSteerMultiplier : 1f);
            float steerDelta = steerInput * effectiveSteerRate * speedFactor * Time.fixedDeltaTime;
            if (forwardSpeed < -0.5f) steerDelta = -steerDelta;

            Quaternion turnRot = Quaternion.Euler(0f, steerDelta, 0f);
            _rb.MoveRotation(_rb.rotation * turnRot);

            // Longitudinal acceleration / braking
            float effectiveMaxSpeed = maxSpeed * (_puddleSlowTimer > 0f ? 0.68f : 1f);
            if (IsGrounded)
            {
                if (accel && !brake)
                {
                    forwardSpeed = Mathf.MoveTowards(forwardSpeed, effectiveMaxSpeed, acceleration * Time.fixedDeltaTime);
                }
                else if (brake)
                {
                    if (forwardSpeed > 0.5f)
                        forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, brakeDeceleration * Time.fixedDeltaTime);
                    else
                        forwardSpeed = Mathf.MoveTowards(forwardSpeed, -5.5f, acceleration * 0.5f * Time.fixedDeltaTime);
                }
                else
                {
                    forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, coastDeceleration * Time.fixedDeltaTime);
                }

                // Lateral grip (looser during drift for satisfying tail slide)
                float lateralSpeed = Vector3.Dot(flatVel, transform.right);
                float grip = IsDrifting ? driftLateralGrip : normalLateralGrip;
                if (_puddleSlowTimer > 0f) grip *= 0.55f;
                lateralSpeed = Mathf.Lerp(lateralSpeed, 0f, grip * Time.fixedDeltaTime);

                Vector3 newFlat = transform.forward * forwardSpeed + transform.right * lateralSpeed;
                if (newFlat.magnitude > effectiveMaxSpeed + 3.5f)
                    newFlat = newFlat.normalized * (effectiveMaxSpeed + 3.5f);

                SetVelocity(new Vector3(newFlat.x, velocity.y, newFlat.z));
                CurrentSpeed = newFlat.magnitude;
            }

            UpdateNearMissDetection();
            UpdateRecoveryCheck(accel);
            UpdateVisuals(steerInput);

            if (AuraAudioManager.Instance != null)
                AuraAudioManager.Instance.SetEngineState(true, NormalizedSpeed, IsDrifting);
        }

        private void UpdateGroundCheck()
        {
            Vector3 origin = transform.position + Vector3.up * 0.45f;
            bool hitGround = Physics.Raycast(origin, Vector3.down, out RaycastHit hit, groundCheckDistance + 0.45f, groundLayers, QueryTriggerInteraction.Ignore);
            IsGrounded = hitGround;

            if (hitGround && hit.collider != null && hit.collider.CompareTag("Ramp"))
            {
                _launchedOffRamp = true;
            }

            if (!IsGrounded)
            {
                _airTime += Time.fixedDeltaTime;
                _wasAirborne = true;
            }
            else if (_wasAirborne)
            {
                bool upright = Vector3.Angle(transform.up, Vector3.up) < 30f;
                if (_launchedOffRamp && _airTime >= minAirTimeForRampAward && upright && _collisionCooldown <= 0f)
                {
                    OnCleanRampLanding?.Invoke();
                }
                _wasAirborne = false;
                _airTime = 0f;
                _launchedOffRamp = false;
            }
        }

        private void UpdateNearMissDetection()
        {
            if (CurrentSpeed < minNearMissSpeed || _collisionCooldown > 0f) return;

            int count = Physics.OverlapSphereNonAlloc(transform.position, nearMissRadius, _nearMissBuffer);
            for (int i = 0; i < count; i++)
            {
                var hazard = _nearMissBuffer[i].GetComponentInParent<HazardObject>();
                if (hazard != null && hazard.CanAwardNearMiss())
                {
                    float dist = Vector3.Distance(transform.position, hazard.transform.position);
                    if (dist <= nearMissRadius && dist >= 1.15f)
                    {
                        hazard.MarkNearMissAwarded();
                        OnNearMiss?.Invoke(hazard);
                    }
                }
            }
        }

        private void UpdateRecoveryCheck(bool tryingToAccelerate)
        {
            float tiltAngle = Vector3.Angle(transform.up, Vector3.up);
            if (tiltAngle > flipAngleThreshold)
                _flipTimer += Time.fixedDeltaTime;
            else
                _flipTimer = 0f;

            if (tryingToAccelerate && CurrentSpeed < stuckSpeedThreshold)
                _stuckTimer += Time.fixedDeltaTime;
            else
                _stuckTimer = 0f;

            if (_flipTimer >= flipRecoveryDelay || _stuckTimer >= stuckRecoveryDelay)
            {
                RecoverToSafeCheckpoint();
            }
        }

        public void RecoverToSafeCheckpoint()
        {
            _flipTimer = 0f;
            _stuckTimer = 0f;
            IsDrifting = false;
            _driftTimer = 0f;
            if (driftSmokeParticles != null) driftSmokeParticles.Stop();

            Vector3 safePos = transform.position + Vector3.up * 1.2f;
            Quaternion safeRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            if (_checkpointTracker != null && _checkpointTracker.TryGetLastSafeTransform(out Vector3 cpPos, out Quaternion cpRot))
            {
                safePos = cpPos + Vector3.up * 0.4f;
                safeRot = cpRot;
            }

            SetVelocity(Vector3.zero);
            _rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(safePos, safeRot);
            OnRecoveredFromStuckOrFlip?.Invoke();
        }

        private void UpdateVisuals(float steerInput)
        {
            float targetLean = -steerInput * maxLeanAngle * Mathf.Clamp01(CurrentSpeed / 10f);
            if (IsDrifting) targetLean += -_driftDirection * driftExtraLean;
            _currentLean = Mathf.Lerp(_currentLean, targetLean, 9f * Time.fixedDeltaTime);

            if (chassisVisual != null)
                chassisVisual.localRotation = Quaternion.Euler(0f, IsDrifting ? _driftDirection * 11f : 0f, _currentLean);

            if (handlebarVisual != null)
                handlebarVisual.localRotation = Quaternion.Euler(0f, steerInput * 26f, 0f);

            float wheelSpin = CurrentSpeed * 115f * Time.fixedDeltaTime;
            if (frontWheel != null) frontWheel.Rotate(Vector3.up, wheelSpin, Space.Self);
            if (rearWheel != null) rearWheel.Rotate(Vector3.up, wheelSpin, Space.Self);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!DrivingEnabled || _collisionCooldown > 0f) return;

            var hazard = collision.collider.GetComponentInParent<HazardObject>();
            bool hardHit = collision.relativeVelocity.magnitude >= 5.5f;

            if (hazard != null && hazard.hazardType == HazardType.Puddle)
            {
                ApplyPuddleSlip();
                return;
            }

            if (hardHit && (hazard != null || !collision.collider.CompareTag("Ramp")))
            {
                if (hazard != null && !hazard.CanTriggerCollisionPenalty())
                    return;

                if (hazard != null) hazard.MarkCollisionTriggered();
                _collisionCooldown = 0.85f;
                IsDrifting = false;
                _driftTimer = 0f;
                if (driftSmokeParticles != null) driftSmokeParticles.Stop();

                if (AuraAudioManager.Instance != null) AuraAudioManager.Instance.PlayCrash();
                OnHardCollision?.Invoke(hazard);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            var hazard = other.GetComponentInParent<HazardObject>();
            if (hazard != null && hazard.hazardType == HazardType.Puddle)
            {
                ApplyPuddleSlip();
            }
        }

        private void ApplyPuddleSlip()
        {
            _puddleSlowTimer = 1.25f;
        }

        private Vector3 GetVelocity()
        {
#if UNITY_6000_0_OR_NEWER
            return _rb.linearVelocity;
#else
            return _rb.velocity;
#endif
        }

        private void SetVelocity(Vector3 v)
        {
#if UNITY_6000_0_OR_NEWER
            _rb.linearVelocity = v;
#else
            _rb.velocity = v;
#endif
        }
    }
}

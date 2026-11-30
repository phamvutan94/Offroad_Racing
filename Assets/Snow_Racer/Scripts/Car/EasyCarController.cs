//______________________________________________
//______________________________________________
// ALIyerEdon
// https://assetstore.unity.com/publishers/23606
//______________________________________________

using UnityEngine;
using System.Collections;
using ALIyerEdon;

namespace ALIyerEdon
{
	#region EnumFields
	public enum InputType
	{
		Keyboard,
		Mobile
	}
	public enum DriveType
	{
		Front,
		Rear,
		FrontRear,
		AllWheels
	}
	#endregion

	public class EasyCarController : MonoBehaviour
	{
		#region Variables

		[Space(3)]
		public DriveType driveWheels = DriveType.Rear;
		public GameObject body;

		[Header("Wheels___________________________________________")]
		public WheelCollider[] Wheel_Colliders;

		public Transform[] Wheel_Transforms;

		// Interior view steering wheel game object
		public Transform steeringWheel;

		// public Transform centerOfMass;
		public Transform centerOfMass;

		[HideInInspector] public float currentSpeed;

		[Header("Engine___________________________________________")]
		public float enginePower = 2000f;
		public float brakePower = 2000f;
		[HideInInspector] public float enginePowerTemp;
		[HideInInspector] public bool nitro_Mode;

		[Header("Inputs___________________________________________")]
		// Speed and Steer limites
		[Range(10,50)]
		public float maxSteer = 43f;
		public float maxSpeed = 74f;
		public float steerSensibility = 10f;
		[Tooltip("Fraction of maxSteer still available at top speed (0.3 = 30%)")]
		[Range(0.05f, 1f)]
		public float highSpeedSteerFactor = 0.3f;
		[Tooltip("How steering shrinks with speed. X = speed / top speed (0..1), Y = 0 (full maxSteer) .. 1 (maxSteer * highSpeedSteerFactor)")]
		public AnimationCurve steerBySpeed = AnimationCurve.Linear(0f, 0f, 1f, 1f);
		[Tooltip("Keeps the front tyres near their grip peak: steering further than the path angle + the tyre's peak slip angle only makes them slide wide")]
		public bool steerAssist = true;
		[Tooltip("Allowed front slip angle as a multiple of the tyre's peak slip angle (1 = exactly at the peak)")]
		public float steerAssistSlip = 1.2f;

		[Header("Anti-roll___________________________________________")]
		[Tooltip("Anti-roll bar stiffness: share of the car's weight pushed per full suspension-travel difference between the left and right wheel of an axle (0 = off)")]
		public float antiRoll = 0.7f;
		[Tooltip("Roll angle (degrees) beyond which the upright assist starts pushing the car back level")]
		public float uprightAngle = 20f;
		[Tooltip("Upright assist strength (angular acceleration per radian of extra roll); 0 = off")]
		public float uprightAssist = 6f;
		[Tooltip("Damping of the roll rate while the upright assist is active")]
		public float uprightDamping = 2f;

		[Header("Wheels___________________________________________")]
		[Tooltip("WheelCollider sub-steps above / below 5 m/s. At the 50 Hz physics step a single step makes the tyre forces oscillate (body twitch, lost grip)")]
		public int substepsFast = 12;
		public int substepsSlow = 15;
		[Tooltip("Share of the brake torque on the rear wheels (front gets the full brakePower). Low keeps the rear tyres gripping so the car does not spin when braking in a turn")]
		[Range(0f, 1f)]
		public float rearBrakeShare = 0.5f;
		[Tooltip("Minimum braking deceleration (g) at full brake; the brake torque is raised to reach it when brakePower is lower. 60% front / 40% rear, the anti-lock keeps it at the grip limit")]
		public float minBrakeDecel = 0.9f;
		[Tooltip("Anti-lock: a wheel whose forward slip exceeds this ratio of the tyre's peak slip has its brake torque released for the step")]
		public float absSlip = 1.5f;
		[Tooltip("Rear brakes release while the car slides sideways more than this (degrees), so braking never adds to a spin")]
		public float rearBrakeSlipAngle = 8f;
		[Tooltip("Rear sideways grip as a multiple of the front. Above 1 the car understeers a little instead of spinning when weight moves forward (lift-off, braking in a turn)")]
		public float rearGripBias = 1.5f;
		// Wheel colliders settings
		public float brakeFriction = 4f;
		public float handBrakeFriction = 0.75f;
		[Tooltip("Rigidbody drag while below maxSpeed (lower = higher reachable top speed)")]
		public float rollingDrag = 0.05f;
		[Tooltip("Rigidbody drag once maxSpeed is reached (soft speed limiter)")]
		public float limiterDrag = 0.3f;

		// Store default max speed for speed limit triggers
		[HideInInspector] public float originalMaxSpeed = 74f;

		// Input values
		[HideInInspector] public float throttleInput;
		[HideInInspector] public float steerInput;
		bool handBrake;

		[HideInInspector] public bool reversing;

		// Catch rigidbody
		Rigidbody rigid;


		[Header("Gears___________________________________________")]
		// Gear values to control engine sound based on gears    
		public int numberOfGears = 7;
		[HideInInspector] public int currentGear;
		float GearFactor;
		[HideInInspector] public float Revs;
		public float GearShiftDelay = 0.7f;
		public float nextGearSpeed = 150;
		public float[] gearRatio;

		bool changingGearUP;
		bool changingGearDown;
		[HideInInspector] public bool Clutch;

		EasyCarAudio vehicleAudio;

		[Header("Lights___________________________________________")]
		// Vehicle lights
		public Light[] brakeLights;
		public Light[] reverseLights;
		public Material brakeMaterial;
		public float minHDR = 2f, maxHDR = 4f;

		[Header("Effects___________________________________________")]
		[Header("Order :  FR-FL-RR-RL")]
		[Space(3)]
		public ParticleSystem[] smoke;
		public float smokeSpeed = 2f;
		// Emit ground particle for this vehicle... 
		public bool enableWheelEffects = true;
		ParticleSystem.EmissionModule[] smokesEmission;
		public GameObject rainParticle;

		// Wheel colliders friction values
		WheelFrictionCurve handBrakeFrictionCurve;
		WheelFrictionCurve brakeFrictionCurve;
		float defaultStiffness_ForwardWheels;
		float defaultStiffness_BackwardWheels;
		float defaultStiffness_Sideways;

		// Detect ground type (road or ground) for shaking and slipping)
		Transform rayPosition;

		[Header("Dynamic Camera___________________________________________")]
		public float defaultFOV = 55f;
		public float nitroFOV = 70f;
		public float dynamicCameraIntensity = 0.5f;
		float originalFOV = 55f;
		Camera mainCamera;
		bool dynamicCamera;

		[Header("Body Shaking___________________________________________")]
		public float collisionShakeIntensity = 1f;
		public float bodyShakeIntensity = 5f;
		public float startDuration = 1.7f;
		public bool exhaustFlame = true;
		[HideInInspector] public bool shaking;

		[HideInInspector] public bool isPlayer = false;

		// Ground check for speed limit
		[HideInInspector] public bool inRoad = true;

		Quaternion bodyStartRotation;
		// Random flame effect for gear up and down mode
		int rnd;

		int difficultyLevel;

		SmoothFollow smoothFollow_1;
		SmoothFollow2 smoothFollow_2;

        #endregion

        private void Awake()
        {
			if (PlayerPrefs.GetInt("Wheel Smoke") == 0)
				enableWheelEffects = false;
			if (PlayerPrefs.GetInt("Wheel Smoke") == 1)
				enableWheelEffects = true;
		}
        void Start()
		{

			// Read smoke particle's emission
			smokesEmission = new ParticleSystem.EmissionModule[smoke.Length];
			for (int e = 0; e < smoke.Length; e++)
				smokesEmission[e] = smoke[e].emission;


			if (body)
				bodyStartRotation = body.transform.localRotation;

			BrakeMaterial(minHDR);

			mainCamera = GameObject.FindGameObjectWithTag("MainCamera").GetComponent<Camera>();
			originalFOV = mainCamera.fieldOfView;
			enginePowerTemp = enginePower;

			difficultyLevel = PlayerPrefs.GetInt("Difficulty Level");
			
			if (FindFirstObjectByType<SmoothFollow>())
				smoothFollow_1 = FindFirstObjectByType<SmoothFollow>();

			if (FindFirstObjectByType<SmoothFollow2>())
				smoothFollow_2 = FindFirstObjectByType<SmoothFollow2>();

			for (int w = 0; w < Wheel_Colliders.Length; w++)
			{
				if (Wheel_Colliders[w].GetComponent<WheelSkidmarks>())
					Wheel_Colliders[w].GetComponent<WheelSkidmarks>().wheelID = w;
			}

			if (gameObject.tag == "Player")
				isPlayer = true;

			if (isPlayer)
			{
				if (PlayerPrefs.GetInt("Dynamic Camera") == 1)
					dynamicCamera = true;
				else
					dynamicCamera = false;
			}

			// Detect ground type (road or ground) for shaking and slipping)
			rayPosition = GetComponent<Car_AI>().rayPosition;

			// Store original max speed value for speed limit trigger
			originalMaxSpeed = maxSpeed;

			StartCoroutine(GearChanging());

			rigid = GetComponent<Rigidbody>();

			// used to smoothing smooth follow camera movement behind vehicle
			rigid.interpolation = RigidbodyInterpolation.Interpolate;

			// Set center of mass to center of mass transform localposition
			rigid.centerOfMass = centerOfMass.localPosition;

			// Get vehicle audio component
			vehicleAudio = GetComponent<EasyCarAudio>();

			// Find back wheels friction to applay hand brake
			handBrakeFrictionCurve = Wheel_Colliders[2].sidewaysFriction;

			// Find front wheels friction to applay brake
			brakeFrictionCurve = Wheel_Colliders[2].forwardFriction;

			defaultStiffness_ForwardWheels = Wheel_Colliders[0].forwardFriction.stiffness;
			defaultStiffness_BackwardWheels = Wheel_Colliders[2].forwardFriction.stiffness;
			defaultStiffness_Sideways = Wheel_Colliders[2].sidewaysFriction.stiffness * rearGripBias;
			handBrakeFrictionCurve.stiffness = defaultStiffness_Sideways;
			Wheel_Colliders[2].sidewaysFriction = handBrakeFrictionCurve;
			Wheel_Colliders[3].sidewaysFriction = handBrakeFrictionCurve;

			// One call configures every WheelCollider of this rigidbody
			Wheel_Colliders[0].ConfigureVehicleSubsteps(5f, substepsFast, substepsSlow);
		}

		// Brake torque for one wheel with anti-lock: released while the tyre is past its grip peak.
		float BrakeTorque(WheelCollider wheel, float torque)
		{
			if (torque <= 0f || absSlip <= 0f) return torque;
			WheelHit hit;
			if (wheel.GetGroundHit(out hit) && Mathf.Abs(hit.forwardSlip) > wheel.forwardFriction.extremumSlip * absSlip)
				return torque * 0.2f;
			return torque;
		}

		// Brakes all four wheels: full on the front, rearBrakeShare on the rear, rear released while sliding sideways.
		void ApplyBrakes(float amount)
		{
			// total torque for minBrakeDecel = m * g * decel * wheel radius
			float needed = rigid.mass * Physics.gravity.magnitude * minBrakeDecel * Wheel_Colliders[0].radius;
			float front = Mathf.Max(brakePower, needed * 0.3f) * amount;
			float rear = Mathf.Max(brakePower * rearBrakeShare, needed * 0.2f) * amount;
			Vector3 v = rigid.linearVelocity; v.y = 0f;
			if (v.sqrMagnitude > 4f)
			{
				Vector3 f = transform.forward; f.y = 0f;
				float slipAngle = Vector3.Angle(f, reversing ? -v : v);
				if (slipAngle > rearBrakeSlipAngle) rear = 0f;
			}
			// braking against the direction of travel: no reverse engine torque, it would lock the rear wheels
			for (int w = 0; w < Wheel_Colliders.Length; w++) Wheel_Colliders[w].motorTorque = 0f;
			Wheel_Colliders[0].brakeTorque = BrakeTorque(Wheel_Colliders[0], front);
			Wheel_Colliders[1].brakeTorque = BrakeTorque(Wheel_Colliders[1], front);
			Wheel_Colliders[2].brakeTorque = BrakeTorque(Wheel_Colliders[2], rear);
			Wheel_Colliders[3].brakeTorque = BrakeTorque(Wheel_Colliders[3], rear);
		}

		//Since you'll be working with physics (rigidbody's velocity), you'll be using fixedupdate
		void FixedUpdate()
		{
			#region Reversing Detection
			// Detect the reversing mode
			float dotP = Vector3.Dot(transform.forward.normalized, rigid.linearVelocity.normalized);
			if (dotP > 0.5f)
			{
				reversing = false;
			}
			else if (dotP < -0.5f)
			{
				reversing = true;
			}
			else
			{
				// Sliding sideways
			}
			#endregion

			// Ground check for camera shake and car slipping
			Ground_Check();

			// Anti-roll bars (front axle: FL-FR, rear axle: RL-RR) and the upright assist
			AntiRollBar(Wheel_Colliders[1], Wheel_Colliders[0]);
			AntiRollBar(Wheel_Colliders[3], Wheel_Colliders[2]);
			UprightAssist();

			#region Wheel Effects
			// Wheel's smoke particle based on the car speed
			for (int s = 0; s < smoke.Length; s++)
			{
				if (enableWheelEffects && !reversing)
				{
					if (currentSpeed > smokeSpeed &&
						vehicleAudio.checkWheel[s] && inRoad)
					{
						smokesEmission[s].enabled = true;
						if (isPlayer)
							smokesEmission[s].rateOverTime = currentSpeed * 2;
						else
							smokesEmission[s].rateOverTime = currentSpeed / 10;
					}
					else
					{
						smokesEmission[s].enabled = false;
					}
				}
				if (!enableWheelEffects)
					smokesEmission[s].enabled = false;
			}
			#endregion
		}

		void Update()
		{
			// Body shaking in cutoff
			if (isPlayer)
			{
				if (shaking)
				{
					float angle;
					if (Clutch)
						angle = Mathf.Sin(Time.time * 30) * (bodyShakeIntensity / 10); 
					else
						angle = Mathf.Sin(Time.time * 30) * (bodyShakeIntensity / 17);

					body.transform.localRotation = Quaternion.AngleAxis(angle, Vector3.forward);
				}
			}

			#region Camera
			if (isPlayer)
			{
				if (nitro_Mode)
				{
					mainCamera.fieldOfView =
						Mathf.Lerp(mainCamera.fieldOfView, nitroFOV, Time.deltaTime);
				}
				else
				{
					mainCamera.fieldOfView =
						Mathf.Lerp(mainCamera.fieldOfView, defaultFOV, Time.deltaTime * 0.77f);
					if (dynamicCamera)
					{
						if (changingGearUP)
						{
							if (smoothFollow_1)
							{
								smoothFollow_1.daynamicCameraIntensity =
									Mathf.Lerp(smoothFollow_1.daynamicCameraIntensity,
									smoothFollow_1.daynamicCameraIntensity - dynamicCameraIntensity,
									Time.deltaTime * 1);
							}
							if (smoothFollow_2)
							{
								smoothFollow_2.daynamicCameraIntensity =
								Mathf.Lerp(smoothFollow_2.daynamicCameraIntensity,
								smoothFollow_2.daynamicCameraIntensity - dynamicCameraIntensity,
								Time.deltaTime * 1);
							}
						}
						else
						{
							if (smoothFollow_1)
							{
								smoothFollow_1.daynamicCameraIntensity =
									Mathf.Lerp(smoothFollow_1.daynamicCameraIntensity, 0,
									Time.deltaTime * 3);
							}
							if (smoothFollow_2)
							{
								smoothFollow_2.daynamicCameraIntensity =
									Mathf.Lerp(smoothFollow_2.daynamicCameraIntensity, 0,
									Time.deltaTime * 3);
							}
						}
					}
				}

				
			}
			#endregion

			// Apply engine inputs
			VehicleEngine();

			// Update current speed and multiply
			currentSpeed = rigid.linearVelocity.magnitude * 2.23693629f;

			#region Wheel Align
			// Align wheel mesh across wheel collider rotation and position
			for (int i = 0; i < Wheel_Colliders.Length; i++)
			{
				Quaternion quat;
				Vector3 position;
				Wheel_Colliders[i].GetWorldPose(out position, out quat);
				Wheel_Transforms[i].transform.position = position;
				Wheel_Transforms[i].transform.rotation = quat;
			}

			// Rotate the steering wheel game object (interior steering wheel)
			if (steeringWheel)
				steeringWheel.rotation =
					transform.rotation * Quaternion.Euler(34f, 0, (Wheel_Colliders[0].steerAngle) * -6);
			#endregion

		}
		// Pushes the more compressed side of an axle up and the other side down, as a real anti-roll bar does,
		// so the body rolls less and the inner wheel stays loaded.
		void AntiRollBar(WheelCollider left, WheelCollider right)
		{
			if (antiRoll <= 0f) return;
			WheelHit hit;
			float travelL = 1f, travelR = 1f;
			bool groundedL = left.GetGroundHit(out hit);
			if (groundedL) travelL = (-left.transform.InverseTransformPoint(hit.point).y - left.radius) / left.suspensionDistance;
			bool groundedR = right.GetGroundHit(out hit);
			if (groundedR) travelR = (-right.transform.InverseTransformPoint(hit.point).y - right.radius) / right.suspensionDistance;
			float force = (travelL - travelR) * antiRoll * rigid.mass * Physics.gravity.magnitude * 0.5f;
			if (groundedL) rigid.AddForceAtPosition(left.transform.up * -force, left.transform.position);
			if (groundedR) rigid.AddForceAtPosition(right.transform.up * force, right.transform.position);
		}

		// Past uprightAngle of roll (on the ground or in the air) the car is pushed back level around its own
		// forward axis only, so climbing and diving on hills (pitch) are not affected.
		void UprightAssist()
		{
			if (uprightAssist <= 0f) return;
			Vector3 forward = transform.forward;
			Vector3 levelRight = Vector3.Cross(Vector3.up, forward);
			if (levelRight.sqrMagnitude < 0.01f) return; // pointing straight up or down
			levelRight.Normalize();
			float roll = Vector3.SignedAngle(levelRight, transform.right, forward);
			float excess = Mathf.Abs(roll) - uprightAngle;
			if (excess <= 0f || Mathf.Abs(roll) > 150f) return; // level enough, or upside down (PlayerAutoFlip handles that)
			float rollRate = Vector3.Dot(rigid.angularVelocity, forward);
			float accel = -Mathf.Sign(roll) * excess * Mathf.Deg2Rad * uprightAssist - rollRate * uprightDamping;
			rigid.AddTorque(forward * accel, ForceMode.Acceleration);
		}

		void Ground_Check()
		{
			// Ground check (road or ground)

			RaycastHit hit;

			if (Physics.Raycast(rayPosition.position, -rayPosition.up, out hit, 3))
			{
				Debug.DrawRay(rayPosition.position, -rayPosition.up * 3, Color.yellow);

				if (hit.transform.tag == "Ground")
				{
					inRoad = true;
				}
				else
				{
					inRoad = false;
				}
			}
		}

		public void VehicleEngine()
		{
			// For engine sound system
			CalculateRevs();

			if (!Clutch)
			{

				#region Speed Limiter
				// Speed limiter
				if (currentSpeed >= maxSpeed)
					rigid.linearDamping = limiterDrag;
				else
					rigid.linearDamping = rollingDrag;
                #endregion

                #region Offroad
                // Camera shaking control on the out of the road (ground tag)
                if (isPlayer)
				{
					vehicleAudio.shakeUtility.currentSpeed = currentSpeed;

					if (inRoad)
						vehicleAudio.shakeUtility.offRoadShaking = false;
					else
						vehicleAudio.shakeUtility.offRoadShaking = true;
				}
                #endregion

                if (currentSpeed <= 7f)
				{
					brakeFrictionCurve.stiffness = brakeFriction;

					Wheel_Colliders[0].forwardFriction = brakeFrictionCurve;
					Wheel_Colliders[1].forwardFriction = brakeFrictionCurve;
					Wheel_Colliders[2].forwardFriction = brakeFrictionCurve;
					Wheel_Colliders[3].forwardFriction = brakeFrictionCurve;
				}
				else
				{
					brakeFrictionCurve.stiffness = defaultStiffness_ForwardWheels;

					Wheel_Colliders[0].forwardFriction = brakeFrictionCurve;
					Wheel_Colliders[1].forwardFriction = brakeFrictionCurve;

					brakeFrictionCurve.stiffness = defaultStiffness_BackwardWheels;

					Wheel_Colliders[2].forwardFriction = brakeFrictionCurve;
					Wheel_Colliders[3].forwardFriction = brakeFrictionCurve;
				}

				#region Drive_Mode
				if (driveWheels == DriveType.Rear)
				{
					if (!reversing)
					{
						Wheel_Colliders[2].motorTorque = enginePower * gearRatio[currentGear + 1] * throttleInput;
						Wheel_Colliders[3].motorTorque = enginePower * gearRatio[currentGear + 1] * throttleInput;

						Wheel_Colliders[2].motorTorque = Mathf.Clamp(Wheel_Colliders[2].motorTorque, -enginePower / 2, enginePower);
						Wheel_Colliders[3].motorTorque = Mathf.Clamp(Wheel_Colliders[3].motorTorque, -enginePower / 2, enginePower);
					}
                    else
                    {
						Wheel_Colliders[2].motorTorque = enginePower * gearRatio[currentGear + 1] * throttleInput * 2;
						Wheel_Colliders[3].motorTorque = enginePower * gearRatio[currentGear + 1] * throttleInput * 2;

						Wheel_Colliders[2].motorTorque = Mathf.Clamp(Wheel_Colliders[2].motorTorque, -enginePower , enginePower);
						Wheel_Colliders[3].motorTorque = Mathf.Clamp(Wheel_Colliders[3].motorTorque, -enginePower , enginePower);
					}
				}
				//__________________________________
				if (driveWheels == DriveType.Front)
				{
					if (!reversing)
					{
						Wheel_Colliders[0].motorTorque = enginePower * throttleInput;
						Wheel_Colliders[1].motorTorque = enginePower * throttleInput;

						Wheel_Colliders[0].motorTorque = Mathf.Clamp(Wheel_Colliders[2].motorTorque, -enginePower / 2, enginePower);
						Wheel_Colliders[1].motorTorque = Mathf.Clamp(Wheel_Colliders[3].motorTorque, -enginePower / 2, enginePower);
					}
                    else
                    {
						Wheel_Colliders[0].motorTorque = enginePower * throttleInput * 2;
						Wheel_Colliders[1].motorTorque = enginePower * throttleInput * 2;

						Wheel_Colliders[0].motorTorque = Mathf.Clamp(Wheel_Colliders[2].motorTorque, -enginePower , enginePower);
						Wheel_Colliders[1].motorTorque = Mathf.Clamp(Wheel_Colliders[3].motorTorque, -enginePower , enginePower);
					}
				}
				//__________________________________
				if (driveWheels == DriveType.FrontRear)
				{
					if (!reversing)
					{
						Wheel_Colliders[0].motorTorque = enginePower * throttleInput;
						Wheel_Colliders[1].motorTorque = enginePower * throttleInput;

						Wheel_Colliders[0].motorTorque = Mathf.Clamp(Wheel_Colliders[2].motorTorque, -enginePower / 2, enginePower);
						Wheel_Colliders[1].motorTorque = Mathf.Clamp(Wheel_Colliders[3].motorTorque, -enginePower / 2, enginePower);

						Wheel_Colliders[2].motorTorque = enginePower * throttleInput;
						Wheel_Colliders[3].motorTorque = enginePower * throttleInput;

						Wheel_Colliders[2].motorTorque = Mathf.Clamp(Wheel_Colliders[2].motorTorque, -enginePower / 2, enginePower);
						Wheel_Colliders[3].motorTorque = Mathf.Clamp(Wheel_Colliders[3].motorTorque, -enginePower / 2, enginePower);
					}
					else
                    {
						Wheel_Colliders[0].motorTorque = enginePower * throttleInput * 2;
						Wheel_Colliders[1].motorTorque = enginePower * throttleInput * 2;

						Wheel_Colliders[0].motorTorque = Mathf.Clamp(Wheel_Colliders[2].motorTorque, -enginePower , enginePower);
						Wheel_Colliders[1].motorTorque = Mathf.Clamp(Wheel_Colliders[3].motorTorque, -enginePower , enginePower);

						Wheel_Colliders[2].motorTorque = enginePower * throttleInput * 2;
						Wheel_Colliders[3].motorTorque = enginePower * throttleInput * 2;

						Wheel_Colliders[2].motorTorque = Mathf.Clamp(Wheel_Colliders[2].motorTorque, -enginePower , enginePower);
						Wheel_Colliders[3].motorTorque = Mathf.Clamp(Wheel_Colliders[3].motorTorque, -enginePower , enginePower);

					}
				}
				//__________________________________
				if (driveWheels == DriveType.AllWheels)
				{
					if (!reversing)
					{
						for (int w = 0; w < Wheel_Colliders.Length; w++)
						{
							Wheel_Colliders[w].motorTorque = enginePower * throttleInput;

							Wheel_Colliders[w].motorTorque = Mathf.Clamp(Wheel_Colliders[2].motorTorque, -enginePower / 2, enginePower);
						}
					}
					else
                    {
						for (int w = 0; w < Wheel_Colliders.Length; w++)
						{
							Wheel_Colliders[w].motorTorque = enginePower * throttleInput * 2;

							Wheel_Colliders[w].motorTorque = Mathf.Clamp(Wheel_Colliders[2].motorTorque, -enginePower , enginePower);
						}
					}
				}
				#endregion

				#region Steer
				// Speed-sensitive limit: full maxSteer at standstill, maxSteer * highSpeedSteerFactor at top speed.
				// Top speed ignores Speed_Limiter zones (they lower maxSpeed temporarily).
				float topSpeed = Mathf.Max(originalMaxSpeed, maxSpeed, 1f);
				float speedT = steerBySpeed.Evaluate(Mathf.Clamp01(currentSpeed / topSpeed));
				float steerLimit = maxSteer * Mathf.Lerp(1f, highSpeedSteerFactor, Mathf.Clamp01(speedT));
				float targetSteer = Mathf.Clamp(maxSteer * steerInput, -steerLimit, steerLimit);

				// Steer assist: keep the front tyres at most steerAssistSlip x their peak slip angle away from the
				// direction the front axle is really moving. More lock only scrubs speed. The front axle velocity
				// includes the body slide, so when the rear steps out the allowed lock shrinks instead of growing
				// with the yaw rate (which fed a spin). Steering always keeps a small share of the limit, and
				// counter-steering (against the yaw) is never limited.
				float forwardSpeed = Vector3.Dot(rigid.linearVelocity, transform.forward);
				float yawRate = Vector3.Dot(rigid.angularVelocity, transform.up);
				if (steerAssist && forwardSpeed > 5f && targetSteer * yawRate >= 0f)
				{
					Vector3 frontAxle = (Wheel_Colliders[0].transform.position + Wheel_Colliders[1].transform.position) * 0.5f;
					Vector3 vFront = rigid.GetPointVelocity(frontAxle);
					float axleAngle = Mathf.Atan2(Vector3.Dot(vFront, transform.right), Mathf.Max(0.1f, Vector3.Dot(vFront, transform.forward))) * Mathf.Rad2Deg;
					float peakSlip = Mathf.Atan(Wheel_Colliders[0].sidewaysFriction.extremumSlip) * Mathf.Rad2Deg * steerAssistSlip;
					float floor = peakSlip * 0.5f;
					if (targetSteer > 0f) targetSteer = Mathf.Min(targetSteer, Mathf.Max(axleAngle + peakSlip, floor));
					else if (targetSteer < 0f) targetSteer = Mathf.Max(targetSteer, Mathf.Min(axleAngle - peakSlip, -floor));
				}

				float steerAngle = Mathf.Lerp(Wheel_Colliders[0].steerAngle, targetSteer, Time.deltaTime * steerSensibility);
				Wheel_Colliders[0].steerAngle = steerAngle;
				Wheel_Colliders[1].steerAngle = steerAngle;
				#endregion

				#region Brake
				// Hand brake state
				if (handBrake)
				{
					// Update friction for hand brake (slip)
					handBrakeFrictionCurve.stiffness = handBrakeFriction;

					Wheel_Colliders[2].sidewaysFriction = handBrakeFrictionCurve;
					Wheel_Colliders[3].sidewaysFriction = handBrakeFrictionCurve;

					Wheel_Colliders[2].brakeTorque = brakePower;
					Wheel_Colliders[3].brakeTorque = brakePower;
				}
				else
				{
					handBrakeFrictionCurve.stiffness = defaultStiffness_Sideways;

					Wheel_Colliders[2].sidewaysFriction = handBrakeFrictionCurve;
					Wheel_Colliders[3].sidewaysFriction = handBrakeFrictionCurve;

					// Brake in forward moving
					if (throttleInput < 0 && !reversing && currentSpeed > 3f)
					{
						brakeFrictionCurve.stiffness = brakeFriction;

						Wheel_Colliders[0].forwardFriction = brakeFrictionCurve;
						Wheel_Colliders[1].forwardFriction = brakeFrictionCurve;

						ApplyBrakes(Mathf.Abs(throttleInput));
						BrakeLights(1f);
						BrakeMaterial(maxHDR);
						ReverseLights(0);
					}

					// Brake in backward moving
					else if (throttleInput > 0 && reversing && currentSpeed > 3f)
					{
						brakeFrictionCurve.stiffness = brakeFriction;

						Wheel_Colliders[0].forwardFriction = brakeFrictionCurve;
						Wheel_Colliders[1].forwardFriction = brakeFrictionCurve;

						ApplyBrakes(Mathf.Abs(throttleInput));
						BrakeLights(1f);
						BrakeMaterial(maxHDR);
						ReverseLights(0);
					}
					// Release brake
					else
					{
						Wheel_Colliders[2].brakeTorque = 0;
						Wheel_Colliders[3].brakeTorque = 0;
						Wheel_Colliders[0].brakeTorque = 0;
						Wheel_Colliders[1].brakeTorque = 0;

						brakeFrictionCurve.stiffness = defaultStiffness_ForwardWheels;

						Wheel_Colliders[0].forwardFriction = brakeFrictionCurve;
						Wheel_Colliders[1].forwardFriction = brakeFrictionCurve;

						BrakeLights(0);
						BrakeMaterial(minHDR);
						ReverseLights(0);
					}
				}

				if (reversing && throttleInput < 0)
				{

					BrakeLights(0);
					BrakeMaterial(minHDR);
					ReverseLights(1f);
				}
				#endregion

			}
		}

		// Apply input system values to the vehicle
		public void Move(float motor, float steer, bool hand)
		{
			if(nitro_Mode)
				throttleInput = 1f;
			else
				throttleInput = motor;

			steerInput = steer;
			handBrake = hand;
		}

		#region Lights
		// Update lights intensity value
		void BrakeLights(float value)
		{
			for (int a = 0; a < brakeLights.Length; a++)
				brakeLights[a].intensity = value;
		}
		void ReverseLights(float value)
		{
			for (int a = 0; a < reverseLights.Length; a++)
				reverseLights[a].intensity = value;
		}
		void BrakeMaterial(float value)
		{
			if (brakeMaterial)
			{
				brakeMaterial.SetColor("_EmissionColor",
					new Vector4(1, 0, 0, 1) * value);
			}
		}
		#endregion

		#region Sound
		// Engine sound system calculation
		// Gear changing only used for sound system
		IEnumerator GearChanging()
		{
			while (true)
			{
				yield return new WaitForSeconds(0.01f);
				if (!reversing)
				{
					float f = Mathf.Abs(currentSpeed / nextGearSpeed);
					float upgearlimit = (1 / (float)numberOfGears) * (currentGear + 1);
					float downgearlimit = (1 / (float)numberOfGears) * currentGear;

					// Changinbg gear down
					if (currentGear > 0 && f < downgearlimit)
					{
						changingGearDown = true;

						currentGear--;

						if (exhaustFlame)
						{
							rnd = Random.Range(0, 2);
							if(rnd == 1)
								vehicleAudio.Play_Flame_Sound();
						}

					}

					// Changing gear Up
					if (f > upgearlimit && (currentGear < (numberOfGears - 1)))
					{

						changingGearUP = true;
						changingGearDown = false;

						if (isPlayer)
							GetComponent<EasyCarAudio>().Play_ChangeGear_Sound();

						// Delay before changing gear up
						yield return new WaitForSeconds(GearShiftDelay);

						changingGearUP = false;

						currentGear++;
					}
				}
				else
				{

					if (reversing)
						currentGear = 0;
				}
			}
		}

		// simple function to add a curved bias towards 1 for a value in the 0-1 range
		private static float CurveFactor(float factor)
		{
			return 1 - (1 - factor) * (1 - factor);
		}

		// unclamped version of Lerp, to allow value to exceed the from-to range
		private static float ULerp(float from, float to, float value)
		{
			return (1.0f - value) * from + value * to;
		}
		// Used for engine sound system    
		private void CalculateGearFactor()
		{
			float f = (1 / (float)numberOfGears);
			// gear factor is a normalised representation of the current speed within the current gear's range of speeds.
			// We smooth towards the 'target' gear factor, so that revs don't instantly snap up or down when changing gear.
			var targetGearFactor = Mathf.InverseLerp(f * currentGear, f * (currentGear + 1), Mathf.Abs(currentSpeed / nextGearSpeed));
			GearFactor = Mathf.Lerp(GearFactor, targetGearFactor, Time.deltaTime * 5f);
		}

		// Used for engine sound system
		private void CalculateRevs()
		{
			// calculate engine revs (for display / sound)
			// (this is done in retrospect - revs are not used in force/power calculations)
			CalculateGearFactor();
			var gearNumFactor = currentGear / (float)numberOfGears;
			var revsRangeMin = ULerp(0f, 1f, CurveFactor(gearNumFactor));
			var revsRangeMax = ULerp(1f, 1f, gearNumFactor);


			#region Gear Changing UP
			if (!Clutch)
			{
				if (!nitro_Mode)
				{
					if (changingGearUP)
					{
						Revs = Mathf.Lerp(Revs, 0.3f, Time.deltaTime * 5);

						enginePower = enginePowerTemp / 1.5f;

						vehicleAudio.engineSource.volume =
							Mathf.Lerp(vehicleAudio.engineSource.volume, 0.1f,
							Time.deltaTime * 2);
					}
					else
					{
						if (changingGearDown)
						{
							Revs = Mathf.Lerp(Revs,
								ULerp(revsRangeMin, revsRangeMax, GearFactor) * gearRatio[currentGear + 1]
								, Time.deltaTime * 100);
						}
						else
						{
							Revs = Mathf.Lerp(Revs,
								ULerp(revsRangeMin, revsRangeMax, GearFactor) * gearRatio[currentGear + 1]
								, Time.deltaTime * 1);
						}
						enginePower = enginePowerTemp;

						vehicleAudio.engineSource.volume =
							Mathf.Lerp(vehicleAudio.engineSource.volume, vehicleAudio.engineVolume,
							Time.deltaTime * 2);
					}
				}
				else
                {
					Revs = Mathf.Lerp(Revs, 1f, Time.deltaTime * 5);
					vehicleAudio.engineSource.pitch = Mathf.Lerp
						(vehicleAudio.engineSource.pitch,
						vehicleAudio.PitchMax * 0.95f,
						Time.deltaTime * 1);
				}
			}
			else
			{
				if (Revs < 0.6f)
					Revs = Mathf.Lerp(Revs, Mathf.Abs(throttleInput), Time.deltaTime * 10);
				else
				{
					if (throttleInput == 1f)
					{
						Revs = Mathf.Lerp(0.6f, 1f, Mathf.PingPong(Time.time / 0.07f, 1));

						shaking = true;

						vehicleAudio.stopRandom = false;

						if (exhaustFlame)
							vehicleAudio.Play_RandomFlame_Sound();
					}
					else
					{
						Revs = Mathf.Lerp(Revs, Mathf.Abs(throttleInput), Time.deltaTime * 10);

						shaking = false;

						vehicleAudio.stopRandom = true;
					}
				}
			}
			#endregion

		}
		#endregion
	}
}
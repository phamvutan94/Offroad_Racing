//______________________________________________
// ALIyerEdon
// https://assetstore.unity.com/publishers/23606
//______________________________________________

using UnityEngine;
using System.Collections;
using ALIyerEdon;

namespace ALIyerEdon
{
	public class InputSystem : MonoBehaviour
	{

		[HideInInspector] public bool canControl = false;

		[Tooltip("Automatically switch between keyboard and mobile controls based on the running platform")]
		public bool autoSwitchPlatform = true;
		// Select control type => Touch or keyboard
		[Tooltip("Keyboard is for desktop and Mobile is for touch platforms")]
		public InputType controlType;


		EasyCarController controller;


		float motorInput, steerInput;
		bool handBrake;

		// read by the tutorial (RaceUI.RaceTutorial): what the player is pressing, keyboard or touch
		public float MotorInput => motorInput;
		public float SteerInput => steerInput;
		public bool HandBrakeHeld => handBrake;

		[Header("Button / keyboard steering")]
		[Tooltip("Seconds for an on/off steer input (arrow buttons, keyboard) to reach full lock. A short tap then only turns a little")]
		public float steerRiseTime = 0.3f;
		[Tooltip("Seconds for an on/off steer input to return to centre after release")]
		public float steerReturnTime = 0.1f;
		// target of the on/off steer inputs (-1, 0, 1); steerInput ramps towards it
		float digitalSteer;

		[Header("Components")]
		ALIyerEdon.Joystick vJoystick;
		bool joystickControl;

		public GameObject joystick;
		public GameObject arrowKeys;

		// Accelerometer controlling
		[Header("Accelerometer")]
		public float accelSensibility = 10f;
		public float accelSmooth = 0.5f;
		Vector3 curAc;
		bool accelInput;

		[Header("Keyboard Keys")]
		public KeyCode CameraSwitch = KeyCode.C;
		public KeyCode HandBrake = KeyCode.Space;
		public KeyCode Nitro = KeyCode.LeftShift;
		public KeyCode Pause = KeyCode.Escape;

		IEnumerator Start()
		{
			if (PlayerPrefs.GetFloat("accelSensibility") == 0)
				PlayerPrefs.SetFloat("accelSensibility", 10f);


			vJoystick = joystick.GetComponent<ALIyerEdon.Joystick>();

			if (autoSwitchPlatform)
			{
#if UNITY_EDITOR
				// In the Editor follow the build target, so Android/iOS projects show the touch controls.
				UnityEditor.BuildTarget target = UnityEditor.EditorUserBuildSettings.activeBuildTarget;
				controlType = (target == UnityEditor.BuildTarget.Android || target == UnityEditor.BuildTarget.iOS)
					? InputType.Mobile : InputType.Keyboard;
#elif UNITY_WEBGL || UNITY_STANDALONE || UNITY_WSA
				controlType = InputType.Keyboard;
#else
				// Note: UNITY_64 used to be in the Keyboard list above; it is also defined on 64-bit Android,
				// which hid the touch controls on phones.
				controlType = InputType.Mobile;
#endif
			}

			Update_InputType();

			yield return new WaitForEndOfFrame();

			controller = GameObject.FindGameObjectWithTag("Player")
				.GetComponent<EasyCarController>();

			GameObject.FindGameObjectWithTag("Player")
				.GetComponent<Car_AI>().enabled = false;
		}

		public void Update_InputType()
        {
			// Arrow keys
			if (PlayerPrefs.GetInt("ControlType") == 0)
			{
				// Controls
				joystick.SetActive(false);
				arrowKeys.SetActive(true);
				// Drive Mode
				joystickControl = false;
				accelInput = false;
			}
			// Joystick
			if (PlayerPrefs.GetInt("ControlType") == 1)
			{
				// Controls
				joystick.SetActive(true);
				arrowKeys.SetActive(false);
				// Drive Mode
				joystickControl = true;
				accelInput = false;
			}
			// Accelerometer
			if (PlayerPrefs.GetInt("ControlType") == 2)
			{
				// Controls
				joystick.SetActive(false);
				arrowKeys.SetActive(false);
				// Drive Mode
				joystickControl = false;
				accelInput = true;
			}

			accelSensibility = PlayerPrefs.GetFloat("accelSensibility");
		}

		void Update()
		{

			if (!controller || !canControl)
				return;

			if (accelInput)
			{
				// Controll steering (mobile)	
				// 		
				if (Input.acceleration.x > 0.2f || Input.acceleration.x < -0.2f)
				{
					// Frame-rate independent (old formula multiplied by deltaTime; /60 keeps the 60 fps feel)
					steerInput = Mathf.Clamp(Input.acceleration.x * accelSensibility / 60f, -1f, 1f);
				}
				else
				{
					steerInput = 0;
				}

			}

			if (joystickControl)
				// Full -1..1 range; smoothing is done by EasyCarController (steerSensibility)
				steerInput = Mathf.Clamp(vJoystick.GetHorizontal(0), -1f, 1f);


			if (controlType == InputType.Keyboard)
			{

				motorInput = KeyInput.Vertical();

				digitalSteer = KeyInput.Horizontal();
				RampSteer();

				if (KeyInput.Held(HandBrake))
					handBrake = true;
				else
					handBrake = false;


				if (KeyInput.Down(CameraSwitch))
					FindFirstObjectByType<CameraSwitch>().NextCamera();

				if (KeyInput.Down(Pause))
					FindFirstObjectByType<Pause_Menu>().Pause();
			}

			if (controlType == InputType.Mobile && Application.isEditor)
				EditorKeyboardFallback();

			// arrow buttons: ramp towards the pressed direction instead of jumping to full lock
			if (controlType == InputType.Mobile && !accelInput && !joystickControl && !keyboardSteer)
				RampSteer();

			controller.Move(motorInput, steerInput, handBrake);

		}

		// Editor only: keep the keyboard usable for testing while the touch controls are shown.
		bool keyboardMotor, keyboardSteer;
		void EditorKeyboardFallback()
		{
			float v = KeyInput.Vertical(), h = KeyInput.Horizontal();
			if (Mathf.Abs(v) > 0.01f) { motorInput = v; keyboardMotor = true; }
			else if (keyboardMotor) { motorInput = 0; keyboardMotor = false; }
			if (!accelInput && !joystickControl)
			{
				if (Mathf.Abs(h) > 0.01f) { digitalSteer = h; keyboardSteer = true; RampSteer(); }
				else if (keyboardSteer) { digitalSteer = 0; keyboardSteer = false; }
			}
			if (KeyInput.Down(HandBrake)) handBrake = true;
			if (KeyInput.Up(HandBrake)) handBrake = false;
			if (KeyInput.Down(CameraSwitch)) Switch_Camera();
			if (KeyInput.Down(Pause)) Pause_Game();
		}

		// Moves steerInput towards digitalSteer: slowly away from centre, quickly back to it (or across it)
		void RampSteer()
		{
			bool outward = Mathf.Abs(digitalSteer) > Mathf.Abs(steerInput) && digitalSteer * steerInput >= 0f;
			float time = outward ? steerRiseTime : steerReturnTime;
			steerInput = time <= 0f ? digitalSteer : Mathf.MoveTowards(steerInput, digitalSteer, Time.deltaTime / time);
		}

		public void Throttle()
		{
			if (controlType == InputType.Mobile)
				motorInput = 1f;
		}

		public void ThrottleRelease()
		{
			if (controlType == InputType.Mobile)
				motorInput = 0;
		}

		public void Steer(bool state)
		{
			// Called once on PointerDown: set the target, Update ramps steerInput towards it
			if (controlType == InputType.Mobile)
				digitalSteer = state ? 1f : -1f;
		}

		public void SteerRelease()
		{
			if (controlType == InputType.Mobile)
				digitalSteer = 0;

		}

		public void Brake(bool state)
		{
			if (controlType == InputType.Mobile)
			{
				if (state)
					motorInput = -1f;
				else
					motorInput = 0;
			}
		}

		public void Hand_Brake(bool state)
		{
			handBrake = state;
		}

		public void LoadLevel(string name)
		{
			UnityEngine.SceneManagement.SceneManager.LoadScene(name);
		}

		public void Pause_Game()
		{
			FindFirstObjectByType<Pause_Menu>().Pause();
		}

		public void Switch_Camera()
		{
			FindFirstObjectByType<CameraSwitch>().NextCamera();
		}
	}
}
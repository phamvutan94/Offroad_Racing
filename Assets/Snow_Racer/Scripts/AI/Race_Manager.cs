//______________________________________________
// ALIyerEdon
// https://assetstore.unity.com/publishers/23606
//______________________________________________

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using ALIyerEdon;

namespace ALIyerEdon
{
    public class Race_Manager : MonoBehaviour
    {
        private class Racer_Position
        {
            public int ID;
            public string Name;
            public float Position;
        }

        [Header("Options ____________________________________________________" +
            "____________________________________________________")]
        [Space(5)]
        public int levelID = 0;
        [HideInInspector] public bool showLocalPosition = false;

        [Header("Race Start ____________________________________________________" +
            "____________________________________________________")]
        [Space(5)]
        public float timeScale = 1f;
        [Tooltip("Real seconds before the race starts (was 3 x timeScale)")]
        public float startDelay = 1f;
        int counterNumbers = 3;
        public int totalLaps = 3;

        // Time attack: only the player's car is spawned and no place award is paid (set before loading the scene)
        public static bool SoloRace;
        [HideInInspector] public GameObject startCounter;

        [Header("User Interface ____________________________________________________" +
            "____________________________________________________")]
        [Space(5)]
        public GameObject startUI;
        public GameObject raceUI;
        public GameObject raceFinishUI;
        public GameObject positionUI;
        public GameObject mobileControls;
        public KeyCode startKey = KeyCode.F;

        [Header("Player Info ____________________________________________________" +
            "____________________________________________________")]
        [Space(5)]
        public UnityEngine.UI.Text playerInfo;
        public UnityEngine.UI.Text lapInfo;
        public UnityEngine.UI.Text[] racerInfo;


        // Racers info class    
        List<Racer_Position> positions = new List<Racer_Position>();
        List<Racer_Position> sortedPositions = new List<Racer_Position>();

        [Header("Racing Elements ____________________________________________________" +
            "____________________________________________________")]
        [Space(5)]
        // Name of the each racer in order
        [HideInInspector] public string[] racerNames;

        // Player cars to spawn at the spawn points
        public GameObject[] playerPrefabs;
        GameObject playerPrefab;

        // Racer cars to spawn at the spawn points
        public GameObject[] racerPrefabs;

        // AI versions of the player cars (same order as playerPrefabs). When set, every AI slot gets a random
        // car from this pool (never the player's car, no duplicates); the slot keeps its path and racer name.
        public GameObject[] aiCarPool;

        // Spawn point for each racer in order
        public Transform[] spawnPositions;

        Car_Position[] carPositions;

        Car_Position playerPosition;

        [HideInInspector] public bool raceStarted;

        bool dontGetKey = false;
        string playerName = "Player";
        bool canStart;

        // Read-only accessors used by the RaceUI HUD/result screens (no scene lookups needed there).
        public Car_Position PlayerPosition => playerPosition;
        public Car_Position[] CarPositions => carPositions;
        public EasyCarController PlayerCar => playerPosition ? playerPosition.GetComponent<EasyCarController>() : null;
        public string PlayerName => playerName;
        public int RacerCount => sortedPositions.Count;
        public string GetRacerNameAtPosition(int index) => index >= 0 && index < sortedPositions.Count ? sortedPositions[index].Name : string.Empty;

        IEnumerator Start()
        {
            RaceUI.GameAudio.RestoreListenerVolume(); // was: AudioListener.volume = 1f (now keeps the Core master volume)

            Time.timeScale = timeScale;

            if (PlayerPrefs.GetInt("Target FPS") > 25)
            {
                Application.targetFrameRate =
                    PlayerPrefs.GetInt("Target FPS");
            }

            if (startUI)
                startUI.SetActive(false);
            if (raceUI)
                raceUI.SetActive(false);
            if (mobileControls)
                mobileControls.SetActive(false);


            FindFirstObjectByType<Start_Counter>().timeScale = timeScale;

            // First racer is the player's prefab
            racerPrefabs[0] = playerPrefabs[PlayerPrefs.GetInt("CarID")];
            if (SoloRace) racerPrefabs = new[] { racerPrefabs[0] };

            // Initial info
            carPositions = new Car_Position[racerPrefabs.Length];
            racerNames = new string[racerPrefabs.Length];

            GameObject[] aiPicks = PickAiCars(PlayerPrefs.GetInt("CarID"));

            // Instantiate racers and prefabs
            for (int i = 0; i < racerPrefabs.Length; i++)
            {
                GameObject prefab = aiPicks != null && i > 0 && aiPicks[i] != null ? aiPicks[i] : racerPrefabs[i];
                GameObject racer = Instantiate(prefab, spawnPositions[i].position,
                     spawnPositions[i].rotation) as GameObject;
                if (prefab != racerPrefabs[i])
                {
                    // the slot's lane and name come from the scene's original racer
                    racer.GetComponent<Car_AI>().pathName = racerPrefabs[i].GetComponent<Car_AI>().pathName;
                    racer.GetComponent<Car_Position>().RacerName = racerPrefabs[i].GetComponent<Car_Position>().RacerName;
                }

                // Show or hide car position on the top of the car
                racer.GetComponent<Car_Position>().displayPosition = false;

                racer.GetComponent<Car_AI>().raceStarted = false;

                racer.GetComponent<Car_Position>().RacerID = i;

                carPositions[i] = racer.GetComponent<Car_Position>();
                racerNames[i] = racerPrefabs[i].GetComponent<Car_Position>().RacerName;

                // Add the racers position class to the list
                Racer_Position newRacePos = new Racer_Position() { Name = racerNames[i], Position = 0 };
                positions.Add(newRacePos);
                sortedPositions.Add(newRacePos);

            }

            playerName = GameObject.FindGameObjectWithTag("Player").GetComponent
                <Car_Position>().RacerName;
            //_________________________________

            // Find car position component of the player car to update UI text info (position + lap)
            playerPosition = GameObject.FindGameObjectWithTag("Player").
                GetComponent<Car_Position>();

            startCounter = FindFirstObjectByType<Start_Counter>().gameObject;

            GameObject.FindGameObjectWithTag("Player")
                .GetComponent<EasyCarController>().Clutch = true;

            FindFirstObjectByType<InputSystem>().canControl = false;

            yield return new WaitForSecondsRealtime(startDelay);
            
            startUI.SetActive(true);
            canStart = true;

            Update_Positions_Display();
        }

        /// Random distinct AI cars for slots 1..n from aiCarPool, skipping the player's car; null when there is no pool.
        GameObject[] PickAiCars(int playerCar)
        {
            if (aiCarPool == null || aiCarPool.Length == 0) return null;
            var candidates = new List<GameObject>();
            for (int c = 0; c < aiCarPool.Length; c++)
                if (c != playerCar && aiCarPool[c] != null) candidates.Add(aiCarPool[c]);
            var picks = new GameObject[racerPrefabs.Length];
            for (int i = 1; i < picks.Length && candidates.Count > 0; i++)
            {
                int k = Random.Range(0, candidates.Count);
                picks[i] = candidates[k];
                candidates.RemoveAt(k);
            }
            return picks;
        }

        public void Update_Positions_Display()
        {
            for (int a = 0; a < FindFirstObjectByType<Start_Finish_UI>().positions.Length; a++)
            {
                try
                {
                    FindFirstObjectByType<Start_Finish_UI>().driversName[a].text =
                       sortedPositions[a].Name.ToString();
                }
                catch { }
            }

            Start_Finish_UI startFinish = startUI.GetComponent<Start_Finish_UI>();
            if (startFinish.totalScores)
                startFinish.totalScores.text = "Total Scores : " + PlayerPrefs.GetInt("TotalScores").ToString();
        }
        public void StartRace_Button()
        {
            if (!dontGetKey)
            {
                StartRace();
                dontGetKey = true;
            }
        }
        public void StartRace()
        {
            StartCoroutine(StartRaceDelay());
        }
        IEnumerator StartRaceDelay()
        {
            FindFirstObjectByType<InputSystem>().canControl = true;

            if (startUI)
                startUI.SetActive(false);
            if (raceUI)
                raceUI.SetActive(true);

            if (GetComponentInChildren<InputSystem>().controlType == InputType.Mobile)
                FindFirstObjectByType<Race_Manager>().mobileControls.SetActive(true);
            else
                FindFirstObjectByType<Race_Manager>().mobileControls.SetActive(false);

            // Enable or disable right side position ui
            if (PlayerPrefs.GetInt("ShowPositionUI") == 3)
                positionUI.SetActive(true);
            else
                positionUI.SetActive(false);

            if (mobileControls)
            {
                if (FindFirstObjectByType<InputSystem>().controlType == InputType.Mobile)
                    mobileControls.SetActive(true);

            }

            yield return new WaitForSeconds(1);

            FindFirstObjectByType<Start_Counter>().StartCounter();

            yield return new WaitForSeconds((counterNumbers) * timeScale);

            foreach (Car_AI carAI in FindObjectsOfType<Car_AI>())
            {
                carAI.raceStarted = true;
                carAI.gameObject.GetComponent<EasyCarController>()
                    .Clutch = false;
            }

            GameObject.FindGameObjectWithTag("Player")
                .GetComponent<EasyCarController>().Clutch = false;

            GameObject.FindGameObjectWithTag("Player")
                                .GetComponent<EasyCarAudio>().stopRandom = true;

            if (GameObject.FindGameObjectWithTag("Player")
                .GetComponent<EasyCarController>().throttleInput > 0.6f)
            {
                GameObject.FindGameObjectWithTag("Player")
                                .GetComponent<EasyCarAudio>().Play_StartSkid_Sound();

              //  FindFirstObjectByType<Screen_Mud>().Apply_Mud(2f);

            }

            foreach (GameObject racerCars in GameObject.FindGameObjectsWithTag("Racer"))
                racerCars.GetComponent<EasyCarAudio>().Play_StartSkid_Sound();

            // User can display the pause menu after race start
            FindFirstObjectByType<Pause_Menu>().raceIsStarted = true;
            FindFirstObjectByType<Nitro_Feature>().raceIsStarted = true;

            foreach (Racer_Nitro rn in GameObject.FindObjectsOfType<Racer_Nitro>())
                rn.raceIsStarted = true;

            yield return new WaitForSeconds(
                GameObject.FindGameObjectWithTag("Player")
                .GetComponent<EasyCarController>().startDuration);

            GameObject.FindGameObjectWithTag("Player")
                .GetComponent<EasyCarController>().shaking = false;
            yield return new WaitForSeconds(1f);

            // Racers can check reverse mode after 2 seconds from the race start 
            foreach (Car_AI carAI in FindObjectsOfType<Car_AI>())
                 carAI.canReverseCheck = true;

         }
         public void Finish_Race()
         {
             GameObject.FindGameObjectWithTag("Player").GetComponent<Car_AI>().enabled = true;
            FindFirstObjectByType<InputSystem>().canControl = false;
            FindFirstObjectByType<CameraSwitch>().SelectCamera(0);

             raceFinishUI.SetActive(true);

            FindFirstObjectByType<Start_Finish_UI>().finishRaceMenu.SetActive(true);
            FindFirstObjectByType<Start_Finish_UI>().startButton.SetActive(false);
            FindFirstObjectByType<Start_Finish_UI>().raceUI.SetActive(false);

             mobileControls.SetActive(false);
             Update_Positions_Display();

             // Update award icons (gold , bronze silver) at race finish menu
             if (SoloRace) { }
             else if (sortedPositions[0].Name == playerName)
                 FindFirstObjectByType<Start_Finish_UI>().Update_Award(0, levelID);
             else if (sortedPositions[1].Name == playerName)
                 FindFirstObjectByType<Start_Finish_UI>().Update_Award(1, levelID);
             else if (sortedPositions[2].Name == playerName)
                 FindFirstObjectByType<Start_Finish_UI>().Update_Award(2, levelID);
             else
                 FindFirstObjectByType<Start_Finish_UI>().Update_Award(3, levelID);

             Start_Finish_UI startFinish = startUI.GetComponent<Start_Finish_UI>();
             if (startFinish.totalScores)
                 startFinish.totalScores.text = "Total Scores : " + PlayerPrefs.GetInt("TotalScores").ToString();
         }


         void Update()
         {
             //  Start race by keyboard shortcut
             if (!dontGetKey)
             {
                 if (canStart)
                 {
                     if (Input.GetKeyDown(startKey))
                     {
                         StartRace();
                         dontGetKey = true;
                     }
                 }
             }


             // Update ui info (player position + current lap   )
             // Legacy text outputs are optional (the RaceUI HUD reads the accessors above instead).
             if (playerInfo)
                 playerInfo.text = "Pos : " + (playerPosition.currentPosition + 1).ToString()
                 + " / " + carPositions.Length.ToString();

             if (lapInfo)
                 lapInfo.text = "Lap : " + Mathf.Max(1, playerPosition.currentLap).ToString() + " / " + totalLaps.ToString();
             //_________________________________

             // Positions info
             for (int pos = 0; pos < racerInfo.Length; pos++)
             {
                 try
                 {
                     if (racerInfo[pos])
                         racerInfo[pos].text = "   " + (pos + 1).ToString() + "   |   " + sortedPositions[pos].Name.ToString();
                 }
                 catch { }
             }
         }

         // List and sort car positions based on the istance form the checkpoints
         public void Update_Position(int racerID, string totalPoints)
         {
             // List and sort racer positions based on the distance from the checkpoint
             positions[racerID].Position = float.Parse(totalPoints);
             sortedPositions = positions.OrderBy(number => number.Position).ToList();

             sortedPositions.Reverse();
             //_________________________________

             for (int b = 0; b < sortedPositions.Count; b++)
             {
                 if (playerPosition.RacerName == sortedPositions[b].Name)
                 {
                     playerPosition.currentPosition = b;
                 }
             }

             // Enable current position icon (on the top of the car) for each racer
             for (int a = 0; a < carPositions.Length; a++)
             {
                 for (int c = 0; c < carPositions.Length; c++)
                 {
                     if (carPositions[a].RacerName == sortedPositions[c].Name)
                     {
                         carPositions[a].Update_Position(c);
                     }
                 }/*
                 if (carPositions[a].RacerName == sortedPositions[0].Name)
             {
                 carPositions[a].Update_Position(0);
              }

             if (carPositions[a].RacerName == sortedPositions[1].Name)
             { 
                 carPositions[a].Update_Position(1);
              }
             if (carPositions[a].RacerName == sortedPositions[2].Name)
             { 
                 carPositions[a].Update_Position(2);
             }
             if (carPositions[a].RacerName == sortedPositions[3].Name)
             {
                 carPositions[a].Update_Position(3);
             }
             if (carPositions[a].RacerName == sortedPositions[4].Name)
             {
                 carPositions[a].Update_Position(4);
             }*/
        }

        //_________________________________

    }

    }
}
#if UNITY_EDITOR
using BlindRide.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlindRide.Gameplay
{
    [InitializeOnLoad]
    internal static class SoloPreview
    {
        private const string SeatKey = "BlindRide.SoloSeat";
        private const string SceneKey = "BlindRide.PreviousStartScene";
        private const string Menu = "Blind Ride/Play Solo/";

        static SoloPreview()
        {
            EditorApplication.playModeStateChanged += RestoreStartScene;
        }

        [MenuItem(Menu + "Blind Driver")]
        private static void Driver() => Play(RideRole.BlindDriver);

        [MenuItem(Menu + "Deaf Front Passenger")]
        private static void Front() => Play(RideRole.DeafPassenger);

        [MenuItem(Menu + "Mute Backseat Passenger")]
        private static void Back() => Play(RideRole.MuteBackseat);

        [MenuItem(Menu + "Blind Driver", true)]
        [MenuItem(Menu + "Deaf Front Passenger", true)]
        [MenuItem(Menu + "Mute Backseat Passenger", true)]
        private static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode;

        private static void Play(RideRole role)
        {
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/GameScene.unity");
            if (scene == null || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            SessionState.SetString(SceneKey, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetInt(SeatKey, (int)role);
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
        }

        internal static void Configure(GameObject car)
        {
            var seat = (RideRole)SessionState.GetInt(SeatKey, -1);
            if (seat == RideRole.Unselected) return;

            car.GetComponent<RidePlayerRig>().Configure(seat);
            if (seat == RideRole.BlindDriver)
                InputSystem.actions?.FindAction("Player/Move")?.Enable();
            else
                car.GetComponent<CarMovement>().SetNetworkInput(Vector2.zero);
        }

        private static void RestoreStartScene(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || SessionState.GetInt(SeatKey, -1) < 0) return;

            string path = SessionState.GetString(SceneKey, "");
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SessionState.EraseString(SceneKey);
            SessionState.EraseInt(SeatKey);
        }
    }
}
#endif

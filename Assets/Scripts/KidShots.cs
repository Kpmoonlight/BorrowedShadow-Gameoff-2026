using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BorrowedShadow
{
    /// <summary>
    /// -kidshots [-shotdir dir]: close-ups of the shadow kid in each mood (menu, idle, walk, jump, fall,
    /// hard landing, looking around, dozing, waking up, reaching the window), then quit.
    /// Starts itself; nothing in the scenes refers to it. Best run windowless (-batchmode).
    /// </summary>
    public class KidShots : MonoBehaviour
    {
        string dir;
        Camera close;
        Transform follow;
        float followHeight;
        StreamWriter log;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            bool run = false;
            string dir = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-kidshots") run = true;
                if (args[i] == "-shotdir" && i + 1 < args.Length) dir = args[i + 1];
            }
            if (!run) return;
            var go = new GameObject("KidShots");
            DontDestroyOnLoad(go);
            var k = go.AddComponent<KidShots>();
            k.dir = string.IsNullOrEmpty(dir) ? Path.Combine(Application.dataPath, "..", "KidShots") : dir;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            log = new StreamWriter(Path.Combine(dir, "kidshots.txt")) { AutoFlush = true };

            // ---- the menu kid ----
            yield return new WaitForSeconds(1.5f);
            var menuKid = FindAnyObjectByType<ShadowKidAnimator>();
            if (menuKid != null)
            {
                Follow(menuKid.transform, 0.1f);
                yield return Shot("00_menu", menuKid);
            }

            // ---- Room 01, on the wall ----
            SceneManager.LoadScene("Room01");
            yield return new WaitForSeconds(1.5f);
            var game = FindAnyObjectByType<GameController>();
            var player = FindAnyObjectByType<ShadowPlayer>();
            var kid = player.GetComponentInChildren<ShadowKidAnimator>();
            game.ToggleMode();
            yield return new WaitForSeconds(1.2f);
            GameInput.BotActive = true;

            if (close != null) Destroy(close.gameObject);   // copy the room's wall camera instead of the menu's
            close = null;
            Follow(null, 0f);
            yield return Shot("01_wall_actual_size", kid);
            Follow(player.transform, 0.05f);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("02_idle", kid);

            player.Teleport(new Vector2(-4.2f, 0.47f));   // open floor, nothing to bump into
            yield return new WaitForSeconds(0.3f);
            // the safety pin's sway, frame by frame: set off, walk, stop
            for (int i = 0; i < 30; i++)
            {
                GameInput.BotMove = i < 16 ? 1f : 0f;
                yield return Shot($"sway_{i:00}", kid);
            }
            yield return new WaitForSeconds(0.4f);
            player.Teleport(new Vector2(-4.2f, 0.47f));
            yield return new WaitForSeconds(0.3f);
            GameInput.BotMove = 1f;
            yield return new WaitForSeconds(0.25f);
            yield return Shot("03_walk_a", kid);
            yield return new WaitForSeconds(0.08f);
            yield return Shot("04_walk_b", kid);

            GameInput.BotMove = 0f;
            yield return new WaitForSeconds(0.4f);
            GameInput.BotJumpHeld = true;
            GameInput.BotQueueJump();
            yield return new WaitForSeconds(0.14f);
            yield return Shot("05_jump_up", kid);
            yield return new WaitUntil(() => player.Velocity.y < -4f);
            yield return Shot("06_falling", kid);
            GameInput.BotJumpHeld = false;
            yield return new WaitUntil(() => player.Grounded);
            yield return new WaitForSeconds(0.08f);
            yield return Shot("07_hard_landing", kid);

            GameInput.BotMove = -1f;
            yield return new WaitForSeconds(0.25f);
            yield return Shot("08_walk_left", kid);
            GameInput.BotMove = 0f;

            yield return new WaitForSeconds(5.6f);
            yield return Shot("09_looks_back", kid);
            yield return new WaitForSeconds(7.0f);
            yield return Shot("10_dozing", kid);

            game.ToggleMode();               // to the room ...
            yield return new WaitForSeconds(1.2f);
            game.ToggleMode();               // ... and straight back: it wakes up
            yield return new WaitUntil(() => game.Mode == GameMode.Wall);
            yield return null;
            yield return Shot("11_wakes_up", kid);

            player.Teleport(game.windowRect.center);
            yield return new WaitForSeconds(0.25f);
            Follow(null, 0f);
            close.enabled = true;
            close.transform.position = new Vector3(game.windowRect.center.x, game.windowRect.center.y, -3.4f);
            yield return Shot("12_reached_window", kid);

            log.Close();
            Application.Quit();
        }

        void Follow(Transform target, float height)
        {
            follow = target;
            followHeight = height;
            if (close == null)
            {
                var main = Camera.main;
                close = new GameObject("KidCloseUp").AddComponent<Camera>();
                close.CopyFrom(main);
                close.depth = main.depth + 50;
                close.fieldOfView = 26f;
                close.nearClipPlane = 0.05f;
                DontDestroyOnLoad(close.gameObject);
            }
            close.enabled = target != null;
        }

        void LateUpdate()
        {
            if (close == null || follow == null) return;
            var p = follow.position;
            close.transform.SetPositionAndRotation(new Vector3(p.x, p.y + followHeight, p.z - 3.2f), Quaternion.identity);
        }

        IEnumerator Shot(string name, ShadowKidAnimator kid)
        {
            yield return null;
            string path = Path.Combine(dir, name + ".png");
            if (Snapshot.CanRenderOffscreen) Snapshot.RenderCamerasToPng(path);
            else
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(path);
            }
            string mood = kid != null ? kid.MoodName : "-";
            string sprite = kid != null && kid.body != null && kid.body.sprite != null ? kid.body.sprite.name : "-";
            log.WriteLine($"{name}: mood={mood} frame={sprite}");
            yield return null;
        }
    }
}

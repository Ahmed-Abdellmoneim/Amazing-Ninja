using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace Amazing_Ninja
{
    /// <summary>
    /// A list of frames plus how long each frame stays on screen.
    /// All frames of all character animations share the same size and anchor
    /// (see tools/process_sprites.py), so they can be swapped without any offset.
    /// </summary>
    sealed class Animation
    {
        public readonly Bitmap[] Frames;
        public readonly float FrameTime;
        public readonly bool Loop;

        public Animation(Bitmap[] frames, float frameTime, bool loop)
        {
            Frames = frames;
            FrameTime = frameTime;
            Loop = loop;
        }

        public float Duration { get { return Frames.Length * FrameTime; } }

        public int FrameAt(float time, float frameTime)
        {
            int i = (int)(time / frameTime);
            if (Loop) return ((i % Frames.Length) + Frames.Length) % Frames.Length;
            return Math.Min(Math.Max(i, 0), Frames.Length - 1);
        }

        public int FrameAt(float time) { return FrameAt(time, FrameTime); }

        public bool IsFinished(float time) { return !Loop && time >= Duration; }
    }

    /// <summary>
    /// Loads every image exactly once at start-up. The original game re-read up to
    /// 28 image files from disk every time an enemy spawned (and never disposed them),
    /// which caused the visible stutter and a steadily growing memory footprint.
    /// </summary>
    sealed class SpriteBank : IDisposable
    {
        public const int AnchorX = 80;    // must match tools/process_sprites.py
        public const int AnchorY = 150;

        readonly List<Bitmap> all = new List<Bitmap>();
        readonly string root;

        public Animation NinjaRun, NinjaAttack, NinjaJump, NinjaLand, NinjaDeath;
        public Animation EnemyIdle, EnemyAttack, EnemyAttackBack, EnemyDeath;
        public Animation Runner;
        public Bitmap Title, PlayButton, TutorialAttack, TutorialJump, GameOver;

        public SpriteBank(string assetsDir)
        {
            root = assetsDir;
            NinjaRun = Anim("ninja_run", 0.045f, true);
            NinjaAttack = Anim("ninja_attack", 0.055f, false);
            NinjaJump = Anim("ninja_jump", 0.034f, true);
            NinjaLand = Anim("ninja_land", 0.05f, false);
            NinjaDeath = Anim("ninja_death", 0.11f, false);

            EnemyIdle = Anim("enemy_idle", 1f, true);
            EnemyAttack = Anim("enemy_attack", 0.06f, false);
            EnemyAttackBack = Anim("enemy_attack_back", 0.06f, false);
            EnemyDeath = Anim("enemy_death", 0.08f, false);

            Runner = Anim("runner", 0.045f, true);

            Title = Load(Path.Combine("UI", "title.png"));
            PlayButton = Load(Path.Combine("UI", "play_button.png"));
            TutorialAttack = Load(Path.Combine("UI", "tutorial_attack.png"));
            TutorialJump = Load(Path.Combine("UI", "tutorial_jump.png"));
            GameOver = Load(Path.Combine("UI", "game_over.png"));
        }

        Animation Anim(string name, float frameTime, bool loop)
        {
            var frames = new List<Bitmap>();
            for (int i = 0; ; i++)
            {
                string rel = Path.Combine("Sprites", string.Format("{0}_{1:00}.png", name, i));
                if (!File.Exists(Path.Combine(root, rel))) break;
                frames.Add(Load(rel));
            }
            if (frames.Count == 0)
                throw new FileNotFoundException("No frames found for animation '" + name + "'", Path.Combine(root, "Sprites"));
            return new Animation(frames.ToArray(), frameTime, loop);
        }

        Bitmap Load(string relativePath)
        {
            string path = Path.Combine(root, relativePath);
            // Copy into a premultiplied-alpha bitmap: it is by far the fastest format for
            // GDI+ to draw, and copying also releases the file lock that new Bitmap(path) keeps.
            using (var src = new Bitmap(path))
            {
                var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(bmp))
                    g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height));
                all.Add(bmp);
                return bmp;
            }
        }

        public void Dispose()
        {
            foreach (var b in all) b.Dispose();
            all.Clear();
        }
    }
}

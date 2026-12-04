using System;
using System.Collections.Generic;
using System.Drawing;

namespace Amazing_Ninja
{
    enum Screen { Title, Tutorial, Playing, GameOver }
    enum NinjaState { Running, Attacking, Airborne, Landing, Dead }
    enum EnemyState { Idle, Attacking, AttackingBack, Dying }

    sealed class Block
    {
        public float X, Top, W;
        public Color Color;
        public float Right { get { return X + W; } }
    }

    sealed class Ninja
    {
        public float X, FootY, VelY;
        public NinjaState State;
        public float AnimTime;
        public int JumpsUsed;
        public bool AttackHitDone;
    }

    sealed class Enemy
    {
        public float X, FootY;
        public EnemyState State;
        public float AnimTime;
    }

    sealed class Runner
    {
        public float X, FootY;
        public Block Block;
        public float AnimTime;
    }

    /// <summary>
    /// All game rules. Works in a fixed 1280x720 virtual space; the window scales it.
    /// Speeds are in pixels per second and every update gets the real elapsed time, so
    /// the game runs at the same speed no matter how fast the machine draws.
    /// </summary>
    sealed class Game
    {
        public const int Width = 1280, Height = 720;

        // Tuning --------------------------------------------------------------
        const float NinjaX = 230f;
        const float Gravity = 2300f;          // px/s^2
        const float JumpSpeed = 840f;         // px/s  -> ~153px high, ~0.73s in the air
        const float StartSpeed = 300f;        // world scroll, px/s
        const float MaxSpeed = 540f;
        const float SpeedGainPerSec = 4f;
        const float FootHalfWidth = 14f;      // how much ground the feet need
        const float BodyHalfWidth = 18f, BodyHeight = 84f;
        const float AttackReach = 155f;       // ninja's sword, measured from body centre
        const float EnemyStrikeReach = 95f;   // enemy attacks when the ninja gets this close
        const float GameOverDelay = 0.9f;

        static readonly int[] BlockWidths = { 200, 300, 400, 500 };
        static readonly int[] BlockHeights = { 200, 225, 250, 275 };
        static readonly Color[] BlockColors =
        {
            Color.FromArgb(76, 175, 80), Color.FromArgb(229, 57, 53), Color.FromArgb(30, 136, 229),
            Color.FromArgb(253, 216, 53), Color.FromArgb(154, 205, 50), Color.FromArgb(141, 110, 99),
        };

        readonly SpriteBank sprites;
        readonly Random rng = new Random();

        public Screen Screen = Screen.Title;
        public int Score, Best;
        public bool Paused;

        readonly List<Block> blocks = new List<Block>();
        readonly List<Enemy> enemies = new List<Enemy>();
        readonly List<Runner> runners = new List<Runner>();
        readonly Ninja ninja = new Ninja();
        float speed, deadTime;
        int spawnedBlocks;
        float screenTime;

        readonly Font scoreFont = new Font("Arial", 44f, FontStyle.Regular, GraphicsUnit.Pixel);
        readonly Font smallFont = new Font("Arial", 22f, FontStyle.Regular, GraphicsUnit.Pixel);
        readonly Font hintFont = new Font("Arial", 26f, FontStyle.Regular, GraphicsUnit.Pixel);
        readonly Dictionary<Color, SolidBrush> brushes = new Dictionary<Color, SolidBrush>();
        readonly SolidBrush fadeBrush = new SolidBrush(Color.FromArgb(215, 255, 255, 255));
        readonly StringFormat center = new StringFormat { Alignment = StringAlignment.Center };
        readonly StringFormat right = new StringFormat { Alignment = StringAlignment.Far };

        public Game(SpriteBank sprites, int best)
        {
            this.sprites = sprites;
            Best = best;
            Reset();
        }

        public Rectangle PlayButtonRect
        {
            get
            {
                var b = sprites.PlayButton;
                int w = 300, h = b.Height * w / b.Width;
                return new Rectangle((Width - w) / 2, 490, w, h);
            }
        }

        void Reset()
        {
            blocks.Clear(); enemies.Clear(); runners.Clear();
            blocks.Add(new Block { X = 0, W = Width + 200, Top = Height - 220, Color = BlockColors[1] });
            ninja.X = NinjaX;
            ninja.FootY = blocks[0].Top;
            ninja.VelY = 0;
            ninja.State = NinjaState.Running;
            ninja.AnimTime = 0;
            ninja.JumpsUsed = 0;
            speed = StartSpeed;
            Score = 0;
            deadTime = 0;
            spawnedBlocks = 0;
            Paused = false;
        }

        // Input ----------------------------------------------------------------

        public void PressStart()
        {
            if (Screen == Screen.Title) { Reset(); SetScreen(Screen.Tutorial); }
            else if (Screen == Screen.GameOver && screenTime > 0.4f) { Reset(); SetScreen(Screen.Tutorial); }
        }

        public void PressJump()
        {
            if (Screen == Screen.Title || Screen == Screen.GameOver) { PressStart(); return; }
            if (Paused) return;
            if (Screen == Screen.Tutorial) SetScreen(Screen.Playing);
            if (ninja.State == NinjaState.Dead || ninja.JumpsUsed >= 2) return;
            ninja.JumpsUsed++;
            ninja.VelY = -JumpSpeed;
            SetNinja(NinjaState.Airborne);
        }

        public void PressAttack()
        {
            if (Screen == Screen.Title || Screen == Screen.GameOver) { PressStart(); return; }
            if (Paused) return;
            if (Screen == Screen.Tutorial) SetScreen(Screen.Playing);
            if (ninja.State == NinjaState.Running || ninja.State == NinjaState.Landing)
            {
                SetNinja(NinjaState.Attacking);
                ninja.AttackHitDone = false;
            }
        }

        public void TogglePause()
        {
            if (Screen == Screen.Playing) Paused = !Paused;
        }

        void SetScreen(Screen s) { Screen = s; screenTime = 0; }

        void SetNinja(NinjaState s)
        {
            ninja.State = s;
            ninja.AnimTime = 0;
        }

        // Update ---------------------------------------------------------------

        public void Update(float dt)
        {
            screenTime += dt;
            if (Paused) return;

            if (Screen == Screen.Tutorial)
            {
                // World waits for the first key press; the ninja runs on the spot.
                ninja.AnimTime += dt;
                return;
            }
            if (Screen != Screen.Playing) return;

            bool alive = ninja.State != NinjaState.Dead;
            float scroll = alive ? speed * dt : 0f;
            if (alive) speed = Math.Min(MaxSpeed, speed + SpeedGainPerSec * dt);

            // Move the world.
            for (int i = blocks.Count - 1; i >= 0; i--)
            {
                blocks[i].X -= scroll;
                if (blocks[i].Right < -50) blocks.RemoveAt(i);
            }
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                var e = enemies[i];
                e.X -= scroll;
                e.AnimTime += dt;
                if (e.State == EnemyState.Dying)
                {
                    e.X += 70f * dt;                       // knocked back
                    if (sprites.EnemyDeath.IsFinished(e.AnimTime)) { enemies.RemoveAt(i); continue; }
                }
                if (e.X < -150) enemies.RemoveAt(i);
            }
            for (int i = runners.Count - 1; i >= 0; i--)
            {
                var r = runners[i];
                r.X -= scroll;
                if (alive) r.X = Math.Max(r.Block.X + 40, r.X - 60f * dt);   // jogs toward the hero
                r.AnimTime += dt;
                if (r.X < -150) runners.RemoveAt(i);
            }

            SpawnBlocks();
            UpdateNinja(dt);
            UpdateEnemies();
            CheckRunners();

            if (ninja.State == NinjaState.Dead)
            {
                deadTime += dt;
                if (deadTime >= GameOverDelay || ninja.FootY > Height + 300)
                {
                    if (Score > Best) Best = Score;
                    SetScreen(Screen.GameOver);
                }
            }
        }

        void UpdateNinja(float dt)
        {
            var n = ninja;
            float animSpeed = speed / StartSpeed;     // run cycle keeps pace with the ground
            n.AnimTime += n.State == NinjaState.Running ? dt * animSpeed : dt;

            Block support = SupportUnder(n.FootY);

            switch (n.State)
            {
                case NinjaState.Running:
                case NinjaState.Attacking:
                case NinjaState.Landing:
                    if (support == null)
                    {
                        // Ran off an edge: start falling, both jumps still available.
                        n.VelY = 0;
                        SetNinja(NinjaState.Airborne);
                        break;
                    }
                    n.FootY = support.Top;
                    if (n.State == NinjaState.Attacking)
                    {
                        if (!n.AttackHitDone && sprites.NinjaAttack.FrameAt(n.AnimTime) >= 1)
                        {
                            n.AttackHitDone = true;
                            TryKillEnemy();
                        }
                        if (sprites.NinjaAttack.IsFinished(n.AnimTime)) SetNinja(NinjaState.Running);
                    }
                    else if (n.State == NinjaState.Landing && sprites.NinjaLand.IsFinished(n.AnimTime))
                    {
                        SetNinja(NinjaState.Running);
                    }
                    break;

                case NinjaState.Airborne:
                case NinjaState.Dead:
                    if (n.State == NinjaState.Dead && support != null && n.VelY >= 0) { n.FootY = support.Top; n.VelY = 0; break; }
                    float prev = n.FootY;
                    n.VelY += Gravity * dt;
                    n.FootY += n.VelY * dt;
                    if (n.VelY > 0)
                    {
                        var landOn = LandingBlock(prev, n.FootY);
                        if (landOn != null)
                        {
                            n.FootY = landOn.Top;
                            n.VelY = 0;
                            if (n.State != NinjaState.Dead)
                            {
                                n.JumpsUsed = 0;
                                SetNinja(NinjaState.Landing);
                            }
                        }
                    }
                    break;
            }

            // Running into the side of a taller block ends the run.
            if (n.State != NinjaState.Dead)
            {
                foreach (var b in blocks)
                {
                    // Blocks only ever arrive from the right, so only the front of the body can hit a wall.
                    bool overlapX = b.X < n.X + BodyHalfWidth && b.Right > n.X + FootHalfWidth;
                    if (overlapX && n.FootY > b.Top + 8f)
                    {
                        Kill();
                        n.VelY = Math.Max(n.VelY, 0);
                        break;
                    }
                }
            }
            if (n.FootY > Height + 40 && n.State != NinjaState.Dead) Kill();
        }

        Block SupportUnder(float footY)
        {
            foreach (var b in blocks)
                if (b.X <= ninja.X + FootHalfWidth && b.Right >= ninja.X - FootHalfWidth && Math.Abs(b.Top - footY) < 1.5f)
                    return b;
            return null;
        }

        Block LandingBlock(float prevFoot, float foot)
        {
            Block best = null;
            foreach (var b in blocks)
                if (b.X <= ninja.X + FootHalfWidth && b.Right >= ninja.X - FootHalfWidth && prevFoot <= b.Top + 0.5f && foot >= b.Top)
                    if (best == null || b.Top < best.Top) best = b;
            return best;
        }

        void Kill()
        {
            if (ninja.State == NinjaState.Dead) return;
            SetNinja(NinjaState.Dead);
            deadTime = 0;
        }

        bool SameLevel(float footY) { return Math.Abs(ninja.FootY - footY) < 45f; }

        void TryKillEnemy()
        {
            foreach (var e in enemies)
            {
                if (e.State == EnemyState.Dying) continue;
                float dx = e.X - ninja.X;
                if (dx > -25f && dx < AttackReach && SameLevel(e.FootY))
                {
                    e.State = EnemyState.Dying;
                    e.AnimTime = 0;
                    Score++;
                }
            }
        }

        void UpdateEnemies()
        {
            foreach (var e in enemies)
            {
                if (e.State == EnemyState.Idle && ninja.State != NinjaState.Dead && SameLevel(e.FootY))
                {
                    float dx = e.X - ninja.X;
                    if (dx >= -25f && dx < EnemyStrikeReach) { e.State = EnemyState.Attacking; e.AnimTime = 0; }
                    else if (dx < -25f && dx > -80f) { e.State = EnemyState.AttackingBack; e.AnimTime = 0; }
                }
                if (e.State == EnemyState.Attacking || e.State == EnemyState.AttackingBack)
                {
                    var anim = e.State == EnemyState.Attacking ? sprites.EnemyAttack : sprites.EnemyAttackBack;
                    // Frame 3 is where the blade comes down.
                    if (anim.FrameAt(e.AnimTime) >= 3 && ninja.State != NinjaState.Dead && SameLevel(e.FootY)
                        && Math.Abs(e.X - ninja.X) < EnemyStrikeReach + 20f)
                        Kill();
                    if (anim.IsFinished(e.AnimTime)) { e.State = EnemyState.Idle; e.AnimTime = 0; }
                }
            }
        }

        void CheckRunners()
        {
            if (ninja.State == NinjaState.Dead) return;
            foreach (var r in runners)
            {
                bool overlapX = Math.Abs(r.X - ninja.X) < BodyHalfWidth + 20f;
                bool overlapY = ninja.FootY > r.FootY - 78f && ninja.FootY - BodyHeight < r.FootY;
                if (overlapX && overlapY) { Kill(); return; }
            }
        }

        void SpawnBlocks()
        {
            Block last = blocks[blocks.Count - 1];
            float minGap = 80f, maxGap = 80f + speed * 0.5f;
            if (last.Right > Width + 20) return;

            float gap = minGap + (float)rng.NextDouble() * (maxGap - minGap);
            int wi = rng.Next(BlockWidths.Length);
            var b = new Block
            {
                X = last.Right + gap,
                W = BlockWidths[wi],
                Top = Height - BlockHeights[rng.Next(BlockHeights.Length)],
                Color = BlockColors[rng.Next(BlockColors.Length)],
            };
            if (spawnedBlocks < 1) b.W = BlockWidths[0];
            blocks.Add(b);
            spawnedBlocks++;
            if (spawnedBlocks <= 2 || wi == 0) return;     // a calm start, and short blocks stay empty

            bool enemy = wi == 1 || rng.Next(2) == 0;
            if (enemy)
                enemies.Add(new Enemy { X = Rand(b.X + 110, b.Right - 70), FootY = b.Top, State = EnemyState.Idle });
            else
                runners.Add(new Runner { X = Rand(b.X + 150, b.Right - 60), FootY = b.Top, Block = b, AnimTime = (float)rng.NextDouble() });
        }

        float Rand(float a, float b) { return b <= a ? a : a + (float)rng.NextDouble() * (b - a); }

        // Autoplay (used to record the README demo) --------------------------------

        public void AutoPlayThink()
        {
            if (Screen == Screen.Title) { if (screenTime > 2.0f) PressStart(); return; }
            if (Screen == Screen.Tutorial) { if (screenTime > 2.5f) PressJump(); return; }
            if (Screen == Screen.GameOver) { if (screenTime > 3.0f) PressStart(); return; }
            if (Paused || ninja.State == NinjaState.Dead) return;

            var n = ninja;
            bool grounded = n.State == NinjaState.Running || n.State == NinjaState.Landing || n.State == NinjaState.Attacking;
            if (grounded)
            {
                foreach (var e in enemies)
                {
                    float dx = e.X - n.X;
                    if (e.State != EnemyState.Dying && dx > 60f && dx < 140f && SameLevel(e.FootY) && n.State != NinjaState.Attacking)
                    { PressAttack(); return; }
                }
                foreach (var r in runners)
                {
                    float dx = r.X - n.X;
                    if (dx > 0 && dx < speed * 0.36f + 25f && SameLevel(r.FootY)) { PressJump(); return; }
                }
                Block support = SupportUnder(n.FootY);
                if (support != null && support.Right - n.X < 10f) { PressJump(); return; }
                foreach (var b in blocks)
                {
                    float dx = b.X - n.X;
                    if (dx > 0 && dx < speed * 0.22f + 20f && b.Top < n.FootY - 1f) { PressJump(); return; }
                }
            }
            else if (n.State == NinjaState.Airborne && n.VelY > 120f && n.JumpsUsed < 2)
            {
                bool groundBelow = false;
                Block ahead = null;
                foreach (var b in blocks)
                {
                    if (b.X <= n.X + FootHalfWidth && b.Right >= n.X - FootHalfWidth && b.Top >= n.FootY - 2f) groundBelow = true;
                    if (b.X > n.X && (ahead == null || b.X < ahead.X)) ahead = b;
                }
                if (!groundBelow && (ahead == null || n.FootY > ahead.Top - 40f || ahead.X - n.X > 120f))
                    PressJump();
            }
        }

        // Drawing --------------------------------------------------------------

        public void Draw(Graphics g)
        {
            g.Clear(Color.White);

            if (Screen == Screen.Title)
            {
                var t = sprites.Title;
                int tw = 760, th = t.Height * tw / t.Width;
                g.DrawImage(t, new Rectangle((Width - tw) / 2, 70, tw, th));
                var p = PlayButtonRect;
                g.DrawImage(sprites.PlayButton, p);
                g.DrawString("Click Play or press Enter", smallFont, Brushes.Gray, Width / 2f, p.Bottom + 20, center);
                return;
            }

            DrawWorld(g);

            if (Screen == Screen.Tutorial)
            {
                var a = sprites.TutorialAttack;
                int aw = (int)(a.Width * 0.62f), ah = (int)(a.Height * 0.62f);
                int ax = (int)ninja.X + 70, ay = (int)ninja.FootY - ah + 5;
                g.DrawImage(a, new Rectangle(ax, ay, aw, ah));
                g.DrawString("Enter to Attack", hintFont, Brushes.Black, ax + aw / 2f, ay - 40, center);

                var j = sprites.TutorialJump;
                int jw = (int)(j.Width * 0.45f), jh = (int)(j.Height * 0.45f);
                int jx = (int)ninja.X - 60, jy = (int)ninja.FootY - 110 - jh;
                g.DrawImage(j, new Rectangle(jx, jy, jw, jh));
                g.DrawString("Tap Space to Jump (twice for a double jump)", hintFont, Brushes.Black, jx, jy - 40);
            }

            if (Screen == Screen.Playing || Screen == Screen.Tutorial)
            {
                g.DrawString(Score.ToString(), scoreFont, Brushes.Black, Width - 30, 14, right);
                g.DrawString("Best " + Best, smallFont, Brushes.Gray, Width - 30, 66, right);
                if (Paused)
                {
                    g.FillRectangle(fadeBrush, 0, 0, Width, Height);
                    g.DrawString("Paused - press P to continue", hintFont, Brushes.Black, Width / 2f, Height / 2f - 20, center);
                }
            }

            if (Screen == Screen.GameOver)
            {
                g.FillRectangle(fadeBrush, 0, 0, Width, Height);
                var go = sprites.GameOver;
                int gw = (int)(go.Width * 0.7f), gh = (int)(go.Height * 0.7f);
                g.DrawImage(go, new Rectangle((Width - gw) / 2, 150, gw, gh));
                g.DrawString("Your score is " + Score + "    Best " + Best, scoreFont, Brushes.Black, Width / 2f, 380, center);
                g.DrawString("Press Enter or Space to play again", hintFont, Brushes.Gray, Width / 2f, 460, center);
            }
        }

        void DrawWorld(Graphics g)
        {
            foreach (var b in blocks)
            {
                int x = (int)Math.Round(b.X), y = (int)Math.Round(b.Top), w = (int)Math.Round(b.W);
                g.FillRectangle(Brush(b.Color), x, y, w, Height - y);
                g.FillRectangle(Brush(ColorUtil.Dark(b.Color, 0.1f)), x, y, w, 8);
            }
            foreach (var r in runners)
                DrawSprite(g, sprites.Runner, r.AnimTime, r.X, r.FootY);
            foreach (var e in enemies)
            {
                Animation a = sprites.EnemyIdle;
                if (e.State == EnemyState.Attacking) a = sprites.EnemyAttack;
                else if (e.State == EnemyState.AttackingBack) a = sprites.EnemyAttackBack;
                else if (e.State == EnemyState.Dying) a = sprites.EnemyDeath;
                DrawSprite(g, a, e.AnimTime, e.X, e.FootY);
            }

            Animation na;
            switch (ninja.State)
            {
                case NinjaState.Attacking: na = sprites.NinjaAttack; break;
                case NinjaState.Airborne: na = sprites.NinjaJump; break;
                case NinjaState.Landing: na = sprites.NinjaLand; break;
                case NinjaState.Dead: na = sprites.NinjaDeath; break;
                default: na = sprites.NinjaRun; break;
            }
            DrawSprite(g, na, ninja.AnimTime, ninja.X, ninja.FootY);
        }

        static void DrawSprite(Graphics g, Animation a, float time, float x, float footY)
        {
            var f = a.Frames[a.FrameAt(time)];
            // Always pass an explicit size: DrawImage(img, x, y) rescales by the file's DPI.
            g.DrawImage(f, new Rectangle((int)Math.Round(x) - SpriteBank.AnchorX,
                (int)Math.Round(footY) - SpriteBank.AnchorY, f.Width, f.Height));
        }

        SolidBrush Brush(Color c)
        {
            SolidBrush b;
            if (!brushes.TryGetValue(c, out b)) { b = new SolidBrush(c); brushes[c] = b; }
            return b;
        }
    }

    static class ColorUtil
    {
        public static Color Dark(Color c, float amount)
        {
            float k = 1f - Math.Max(0.15f, amount + 0.15f);
            return Color.FromArgb(c.A, (int)(c.R * k), (int)(c.G * k), (int)(c.B * k));
        }
    }
}

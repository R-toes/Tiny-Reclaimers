using System.Collections.Generic;
using UnityEngine;
using TrashTD.Combat;
using TrashTD.Core.Grid;
using TrashTD.Data;
using TrashTD.Enemies;
using TrashTD.Systems;

namespace TrashTD.Operators
{
    /// <summary>
    /// Cornetto: 2-star Sniper that works like a mortar. He cannot hit the two tiles in front of him; his range is a 3x3
    /// square starting on the third tile (set on the data asset's range pattern). Each shell blasts a small circle around
    /// where it lands for physical area damage. Every 4th attack is a screech instead of a shell: it hits every enemy in his
    /// range grid, ground enemies included, for <see cref="ScreechDamageMultiplier"/> of the damage a shell does, and knocks
    /// every flying enemy there out of the sky: they fall to the ground and are stunned for <see cref="KnockdownSeconds"/>
    /// (see <c>EnemyBase.KnockDown</c>). Like every sniper he aims at flyers first, then at the enemy closest to the exit.
    /// </summary>
    public sealed class CornettoOperator : SniperOperator
    {
        /// <summary>Every this-many attacks is a screech instead of a shell.</summary>
        public const int AttacksPerScreech = 4;

        /// <summary>A screech deals this share of the damage a shell does (to every enemy in his range grid).</summary>
        public const float ScreechDamageMultiplier = 0.5f;

        /// <summary>Blast radius in tiles: the landing tile and the four beside it (diagonals are about 1.41 away).</summary>
        public const float BlastRadiusTiles = 1.05f;

        /// <summary>The 2nd upgrade's blast radius in tiles: the whole 3x3 square around the landing tile (its edges are 1.5 away).</summary>
        public const float UpgradedBlastRadiusTiles = 1.5f;

        /// <summary>The 2nd upgrade's damage: his ATK is multiplied by this (shells and screech).</summary>
        public const float UpgradedDamageMultiplier = 1.25f;

        /// <summary>The 2nd upgrade's attack speed: +10%, so his attack interval is divided by 1.1.</summary>
        public const float UpgradedAttackSpeedMultiplier = 1.1f;

        /// <summary>The 1st upgrade's slow on ground enemies hit by the screech: this share of their move speed...</summary>
        public const float ScreechSlowMultiplier = 0.75f;

        /// <summary>...for this many seconds.</summary>
        public const float ScreechSlowSeconds = 2f;

        /// <summary>How long a knocked-down flyer lies on the ground, stunned.</summary>
        public const float KnockdownSeconds = 2f;

        private static readonly Color ShellColor = new Color(1f, 0.55f, 0.18f);
        private static readonly Color ScreechColor = new Color(1f, 0.82f, 0.45f); // the sound waves in his art

        /// <summary>The 1st upgrade (3 stars): the screech also slows the ground enemies it hits.</summary>
        public bool HasFirstUpgrade => currentRarity >= OperatorRarity.Star3;

        /// <summary>The 2nd upgrade (4 stars): his shells blast the whole 3x3 square around where they land.</summary>
        public bool HasSecondUpgrade => currentRarity >= OperatorRarity.Star4;

        /// <summary>The shell's blast radius in tiles at the current rarity.</summary>
        public float BlastRadiusInTiles => HasSecondUpgrade ? UpgradedBlastRadiusTiles : BlastRadiusTiles;

        private int attacksSinceScreech;
        private CornettoSpriteAnimation spriteAnimation;
        private float lastAttackInterval;

        /// <summary>Attacks made since the last screech (0 to <see cref="AttacksPerScreech"/> - 1).</summary>
        public int AttacksSinceScreech => attacksSinceScreech;

        /// <summary>The next attack is the screech.</summary>
        public bool IsNextAttackScreech => attacksSinceScreech + 1 >= AttacksPerScreech;

        private CornettoSpriteAnimation SpriteAnimation
        {
            get
            {
                if (spriteAnimation == null) spriteAnimation = GetComponentInChildren<CornettoSpriteAnimation>(true);
                return spriteAnimation;
            }
        }

        public override void Initialize(OperatorData operatorData, OperatorRarity rarity, OperatorFacing operatorFacing = OperatorFacing.Right)
        {
            base.Initialize(operatorData, rarity, operatorFacing);
            attacksSinceScreech = 0;
        }

        public override float GetAttackInterval()
        {
            lastAttackInterval = base.GetAttackInterval();
            if (HasSecondUpgrade) lastAttackInterval /= UpgradedAttackSpeedMultiplier;
            return lastAttackInterval;
        }

        public override int CurrentATK =>
            HasSecondUpgrade ? Mathf.RoundToInt(base.CurrentATK * UpgradedDamageMultiplier) : base.CurrentATK;

        protected override void OnRetreated()
        {
            SpriteAnimation?.CancelAttack();
            base.OnRetreated();
        }

        protected override void Update()
        {
            base.Update();
            UpdateAttackWindup();
        }

        /// <summary>Starts the rearing-up animation shortly before the shell is due, if something is in range.</summary>
        private void UpdateAttackWindup()
        {
            CornettoSpriteAnimation anim = SpriteAnimation;
            if (anim == null || !anim.HasAttackAnimation) return;

            if (!isDeployed)
            {
                anim.CancelAttack();
                return;
            }

            if (IsCombatPaused || isStunned || isBound)
            {
                anim.CancelWindup();
                return;
            }

            if (anim.IsWindingUp)
            {
                EnemyBase windupTarget = FindTarget();
                if (windupTarget == null || !CanAttackTarget(windupTarget))
                    anim.CancelWindup();
                return;
            }

            if (anim.IsRecovering) return;

            bool screech = IsNextAttackScreech;
            float timeUntilFire = lastAttackInterval - attackTimer;
            if (timeUntilFire <= 0f || timeUntilFire > CornettoSpriteAnimation.GetWindupDuration(screech))
                return;

            EnemyBase target = FindTarget();
            if (target != null && CanAttackTarget(target))
                anim.BeginAttack(timeUntilFire, screech);
        }

        /// <summary>What a shell deals to an enemy with this DEF (physical, 100% ATK).</summary>
        public static int GetBlastDamage(int atk, int def) => DamageCalculator.CalculateDamage(atk, def);

        /// <summary>What a screech deals to an enemy with this DEF (physical, <see cref="ScreechDamageMultiplier"/> of ATK).</summary>
        public static int GetScreechDamage(int atk, int def) =>
            DamageCalculator.CalculateDamage(Mathf.RoundToInt(atk * ScreechDamageMultiplier), def);

        public override void Attack(EnemyBase target)
        {
            if (target == null || !isDeployed || EnemyManager.Instance == null)
                return;

            // Counted when the attack is made, so the 4th is always the screech
            bool screech = IsNextAttackScreech;
            attacksSinceScreech = screech ? 0 : attacksSinceScreech + 1;

            CornettoSpriteAnimation anim = SpriteAnimation;
            if (screech)
            {
                anim?.Fire(true);
                PlayAttackSound();
                ApplyScreech();
                return;
            }

            GridManager gridManager = FindAnyObjectByType<GridManager>();
            float cellSize = gridManager != null ? gridManager.CellSize : 1f;

            Vector3 muzzle = ProjectileOrigin;
            if (anim != null)
            {
                anim.Fire();
                muzzle = anim.GetMuzzleWorldPosition();
            }

            PlayAttackSound();
            float radius = BlastRadiusInTiles * cellSize;
            CornettoMortarShell.Fire(
                muzzle,
                target,
                target.transform.position,
                cellSize,
                landing => ApplyBlast(landing, radius));
        }

        public override bool TryGetProjectileLook(OperatorData operatorData, out ProjectileLook look)
        {
            look = new ProjectileLook(ProjectileStyle.Rocket, ShellColor);
            return true;
        }

        /// <summary>The shell comes down: a blast circle of physical damage. Each enemy is hit once.</summary>
        public void ApplyBlast(Vector3 center, float radius)
        {
            if (EnemyManager.Instance == null || data == null) return;

            AoeBlastVisual.PlayCircle(center, radius, ShellColor, AoeStyle.Explosion);
            PlayImpactSound(); // the explosion, even if the target moved out of the blast

            List<EnemyBase> blastTargets = EnemyManager.Instance.GetEnemiesInRadius(center, radius, data.position);
            var uniqueTargets = new HashSet<EnemyBase>();
            for (int i = 0; i < blastTargets.Count; i++)
            {
                EnemyBase enemy = blastTargets[i];
                if (enemy == null || enemy.IsDead || !uniqueTargets.Add(enemy))
                    continue;

                int damage = GetBlastDamage(CurrentATK, enemy.CurrentDEF);
                enemy.TryTakeAttackDamage(damage, DamageType.Physical, this);
            }
        }

        /// <summary>Circle waves from the middle of the range grid, the last one reaching the corners of its outer cells.</summary>
        private static void PlayScreechWaves(GridCell[] cells, float cellSize)
        {
            if (cells.Length == 0) return;

            Vector3 center = Vector3.zero;
            for (int i = 0; i < cells.Length; i++)
                center += cells[i].WorldPosition;
            center /= cells.Length;

            float radius = 0f;
            for (int i = 0; i < cells.Length; i++)
                radius = Mathf.Max(radius, Vector3.Distance(cells[i].WorldPosition, center));
            ScreechWaveVisual.Play(center, radius + cellSize * 0.5f, ScreechColor);
        }

        /// <summary>
        /// A plain move-speed slow (<see cref="ScreechSlowMultiplier"/> for <see cref="ScreechSlowSeconds"/>): no chill, no ice
        /// and no blue tint, because his screech is sound and not cold.
        /// </summary>
        private static void SlowEnemy(EnemyBase enemy) =>
            enemy.ApplyPlainSlow(ScreechSlowMultiplier, ScreechSlowSeconds);

        /// <summary>
        /// The screech: every enemy in his range grid takes reduced physical damage (ground enemies too), and every flying
        /// one still alive falls to the ground, stunned. From 3 stars (<see cref="HasFirstUpgrade"/>) the ground ones are also slowed. Returns how many enemies it reached.
        /// </summary>
        public int ApplyScreech()
        {
            if (EnemyManager.Instance == null || data == null || deployedCell == null) return 0;

            GridManager gridManager = FindAnyObjectByType<GridManager>();
            if (gridManager == null) return 0;

            GridCell[] cells = gridManager.GetCellsInRange(deployedCell.GridPosition, GetRangePattern(), Facing);
            PlayScreechWaves(cells, gridManager.CellSize);

            List<EnemyBase> inRange = EnemyManager.Instance.GetEnemiesInCells(cells, data.position);
            if (inRange == null) return 0;

            var unique = new HashSet<EnemyBase>();
            for (int i = 0; i < inRange.Count; i++)
            {
                EnemyBase enemy = inRange[i];
                if (enemy == null || enemy.IsDead || !unique.Add(enemy))
                    continue;

                enemy.TryTakeAttackDamage(GetScreechDamage(CurrentATK, enemy.CurrentDEF), DamageType.Physical, this);
                if (enemy.IsDead) continue;

                if (enemy.MovementType == EnemyMovementType.Air)
                    enemy.KnockDown(KnockdownSeconds);
                else if (HasFirstUpgrade)
                    SlowEnemy(enemy);
            }

            return unique.Count;
        }
    }
}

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
    /// where it lands for physical area damage, and every 4th shell knocks the flying enemies it hits out of the sky:
    /// they fall to the ground and are stunned for <see cref="KnockdownSeconds"/> (see <c>EnemyBase.KnockDown</c>).
    /// Like every sniper he aims at flyers first, then at the enemy closest to the exit.
    /// </summary>
    public sealed class CornettoOperator : SniperOperator
    {
        /// <summary>Every this-many shells is the one that knocks flyers down.</summary>
        public const int ShotsPerKnockdown = 4;

        /// <summary>Blast radius in tiles: the landing tile and the four beside it (diagonals are about 1.41 away).</summary>
        public const float BlastRadiusTiles = 1.05f;

        /// <summary>How long a knocked-down flyer lies on the ground, stunned.</summary>
        public const float KnockdownSeconds = 2f;

        private static readonly Color ShellColor = new Color(1f, 0.55f, 0.18f);

        private int shotsSinceKnockdown;
        private CornettoSpriteAnimation spriteAnimation;
        private float lastAttackInterval;

        /// <summary>Shells fired since the last knockdown shell (0 to <see cref="ShotsPerKnockdown"/> - 1).</summary>
        public int ShotsSinceKnockdown => shotsSinceKnockdown;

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
            shotsSinceKnockdown = 0;
        }

        public override float GetAttackInterval()
        {
            lastAttackInterval = base.GetAttackInterval();
            return lastAttackInterval;
        }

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

            float timeUntilFire = lastAttackInterval - attackTimer;
            if (timeUntilFire <= 0f || timeUntilFire > CornettoSpriteAnimation.WindupDuration)
                return;

            EnemyBase target = FindTarget();
            if (target != null && CanAttackTarget(target))
                anim.BeginAttack(timeUntilFire);
        }

        /// <summary>What a shell deals to an enemy with this DEF (physical, 100% ATK).</summary>
        public static int GetBlastDamage(int atk, int def) => DamageCalculator.CalculateDamage(atk, def);

        public override void Attack(EnemyBase target)
        {
            if (target == null || !isDeployed || EnemyManager.Instance == null)
                return;

            GridManager gridManager = FindAnyObjectByType<GridManager>();
            float cellSize = gridManager != null ? gridManager.CellSize : 1f;

            // Counted when the shell is fired, so the 4th shell is always the heavy one
            shotsSinceKnockdown++;
            bool knockdown = shotsSinceKnockdown >= ShotsPerKnockdown;
            if (knockdown) shotsSinceKnockdown = 0;

            CornettoSpriteAnimation anim = SpriteAnimation;
            Vector3 muzzle = ProjectileOrigin;
            if (anim != null)
            {
                anim.Fire();
                muzzle = anim.GetMuzzleWorldPosition();
            }

            PlayAttackSound();
            float radius = BlastRadiusTiles * cellSize;
            CornettoMortarShell.Fire(
                muzzle,
                target,
                target.transform.position,
                cellSize,
                ShellColor,
                knockdown,
                landing => ApplyBlast(landing, radius, knockdown));
        }

        public override bool TryGetProjectileLook(OperatorData operatorData, out ProjectileLook look)
        {
            look = new ProjectileLook(ProjectileStyle.Rocket, ShellColor);
            return true;
        }

        /// <summary>
        /// The shell comes down: a blast circle of physical damage, and on the knockdown shell every flying enemy it
        /// hurt falls to the ground, stunned. Each enemy is hit once.
        /// </summary>
        public void ApplyBlast(Vector3 center, float radius, bool knockdown)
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

                bool flying = enemy.MovementType == EnemyMovementType.Air;
                int damage = GetBlastDamage(currentATK, enemy.CurrentDEF);
                bool hurt = enemy.TryTakeAttackDamage(damage, DamageType.Physical, this);
                if (hurt && knockdown && flying && !enemy.IsDead)
                    enemy.KnockDown(KnockdownSeconds);
            }
        }
    }
}

using System.Reflection;
using BepInEx.Logging;
using StarterAssets;
using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// Локальные моды игрока: speedhack, noclip, fly.
    /// Движение игры идёт через FirstPersonController.Move() (CharacterController).
    /// Для noclip/fly глушим встроенное движение флагом isTeleporting и двигаем transform сами.
    /// Всё клиентское — работает и у хоста, и у гостя.
    /// </summary>
    internal class PlayerMods
    {
        internal static ManualLogSource Log;

        /* кэш приватного поля _controller у FirstPersonController */
        private static readonly FieldInfo ControllerField =
            typeof(FirstPersonController).GetField("_controller", BindingFlags.NonPublic | BindingFlags.Instance);

        internal bool SpeedEnabled;
        internal float SpeedMultiplier = 2.5f;

        internal bool NoclipEnabled;
        internal bool FlyEnabled;
        internal float FlySpeed = 12f;

        /* выставляется снаружи (Plugin), когда открыто меню — чтобы WASD в текстполях не двигал игрока */
        internal bool SuppressMovementInput;

        /* оригинальные скорости, чтобы вернуть при выключении */
        private bool _speedCaptured;
        private float _origMove, _origSprint;

        private CharacterController _cc;
        private FirstPersonController _fpc;
        private Camera _cam;

        private FirstPersonController FPC
        {
            get
            {
                if (_fpc == null) _fpc = FirstPersonController.Instance;
                return _fpc;
            }
        }

        private CharacterController CC
        {
            get
            {
                if (_cc == null && FPC != null)
                    _cc = ControllerField?.GetValue(FPC) as CharacterController
                          ?? FPC.GetComponent<CharacterController>();
                return _cc;
            }
        }

        private Camera Cam
        {
            get
            {
                if (_cam == null)
                    _cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
                return _cam;
            }
        }

        /* Вызывается каждый кадр из Plugin.Update */
        internal void Tick()
        {
            var fpc = FPC;
            if (fpc == null) { _speedCaptured = false; return; }

            ApplySpeed(fpc);
            ApplyNoclipFly(fpc);
        }

        /* ---------- speedhack ---------- */

        private void ApplySpeed(FirstPersonController fpc)
        {
            if (SpeedEnabled)
            {
                if (!_speedCaptured)
                {
                    _origMove = fpc.MoveSpeed;
                    _origSprint = fpc.SprintSpeed;
                    _speedCaptured = true;
                }
                /* _speed клампится в SprintSpeed → задираем обе */
                fpc.MoveSpeed = _origMove * SpeedMultiplier;
                fpc.SprintSpeed = _origSprint * SpeedMultiplier;
            }
            else if (_speedCaptured)
            {
                fpc.MoveSpeed = _origMove;
                fpc.SprintSpeed = _origSprint;
                _speedCaptured = false;
            }
        }

        /* ---------- noclip + fly ---------- */

        private void ApplyNoclipFly(FirstPersonController fpc)
        {
            bool active = NoclipEnabled || FlyEnabled;

            if (!active)
            {
                /* вернуть управление движку, если только что выключили */
                if (_movementHijacked)
                {
                    fpc.isTeleporting = false;
                    if (CC != null) CC.enabled = true;
                    _movementHijacked = false;
                }
                return;
            }

            /* перехват: глушим встроенный Move() и сами рулим transform */
            fpc.isTeleporting = true;          // ветка !isTeleporting в Move() пропускает _controller.Move
            if (NoclipEnabled && CC != null && CC.enabled)
                CC.enabled = false;            // снять коллизии со стенами
            else if (!NoclipEnabled && CC != null && !CC.enabled)
                CC.enabled = true;             // fly без noclip — коллизии оставляем
            _movementHijacked = true;

            MoveManual(fpc);
        }

        private bool _movementHijacked;

        private void MoveManual(FirstPersonController fpc)
        {
            var cam = Cam;
            if (cam == null) return;

            /* меню открыто — не двигаемся от WASD (чтобы печатать в текстполях) */
            if (SuppressMovementInput) return;

            float speed = FlySpeed * Time.deltaTime;
            Vector3 fwd = cam.transform.forward;
            Vector3 right = cam.transform.right;

            if (!FlyEnabled)
            {
                /* noclip без полёта — горизонтальное движение, без вертикали камеры */
                fwd.y = 0f; right.y = 0f;
                fwd.Normalize(); right.Normalize();
            }

            Vector3 move = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) move += fwd;
            if (Input.GetKey(KeyCode.S)) move -= fwd;
            if (Input.GetKey(KeyCode.D)) move += right;
            if (Input.GetKey(KeyCode.A)) move -= right;

            if (FlyEnabled)
            {
                if (Input.GetKey(KeyCode.Space)) move += Vector3.up;
                if (Input.GetKey(KeyCode.LeftControl)) move += Vector3.down;
            }

            if (Input.GetKey(KeyCode.LeftShift)) speed *= 2f;

            if (move != Vector3.zero)
                fpc.transform.position += move.normalized * speed;
        }

        /* аккуратно снять все хаки (вызов при выгрузке/смене сцены) */
        internal void ResetAll()
        {
            var fpc = FPC;
            if (fpc != null)
            {
                if (_speedCaptured)
                {
                    fpc.MoveSpeed = _origMove;
                    fpc.SprintSpeed = _origSprint;
                }
                if (_movementHijacked)
                {
                    fpc.isTeleporting = false;
                    if (CC != null) CC.enabled = true;
                }
            }
            _speedCaptured = false;
            _movementHijacked = false;
            SpeedEnabled = NoclipEnabled = FlyEnabled = false;
        }
    }
}

using System;
using LaoWu.Core;
using UnityEngine;

namespace LaoWu.Game
{
    /// <summary>
    /// Unified input: keyboard (WASD move, Shift sprint, Space/J light, L heavy, E interact,
    /// G/C groom & nap, Q hiss, R yowl, T skill) plus touch UI. Automated tests can force a command.
    /// </summary>
    public class PlayerInput : MonoBehaviour
    {
        public VirtualJoystick Joystick;
        public TouchButton AttackButton;
        public TouchButton InteractButton;
        public TouchButton GroomButton;
        public TouchButton SprintButton;
        public TouchButton HeavyButton;
        public TouchButton HissButton;
        public TouchButton YowlButton;
        public TouchButton SkillButton;

        public bool ForceCommand;
        public InputCommand Forced;

        public InputCommand Read()
        {
            if (ForceCommand) return Forced;

            var cmd = new InputCommand();
            float kx = Input.GetAxisRaw("Horizontal");
            float ky = Input.GetAxisRaw("Vertical");
            cmd.MoveX = kx;
            cmd.MoveY = ky;

            if (Joystick != null && Joystick.Value.sqrMagnitude > 0.02f)
            {
                cmd.MoveX = Joystick.Value.x;
                cmd.MoveY = Joystick.Value.y;
            }

            cmd.Attack = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.J) || (AttackButton != null && AttackButton.Held);
            cmd.Interact = Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.K) || Input.GetKey(KeyCode.F) || (InteractButton != null && InteractButton.Held);
            cmd.Sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || (SprintButton != null && SprintButton.Held);
            cmd.Heavy = Input.GetKey(KeyCode.L) || (HeavyButton != null && HeavyButton.Held);
            cmd.Hiss = Input.GetKey(KeyCode.Q) || (HissButton != null && HissButton.Held);
            cmd.Yowl = Input.GetKey(KeyCode.R) || (YowlButton != null && YowlButton.Held);
            cmd.Skill = Input.GetKey(KeyCode.T) || (SkillButton != null && SkillButton.Held);
            cmd.Groom = Input.GetKey(KeyCode.G) || Input.GetKey(KeyCode.C) || (GroomButton != null && GroomButton.Held);

            float m = (float)Math.Sqrt(cmd.MoveX * cmd.MoveX + cmd.MoveY * cmd.MoveY);
            if (m > 1f)
            {
                cmd.MoveX /= m;
                cmd.MoveY /= m;
            }
            return cmd;
        }
    }
}

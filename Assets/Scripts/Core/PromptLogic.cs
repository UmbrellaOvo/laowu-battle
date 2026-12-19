using System;

namespace LaoWu.Core
{
    public enum PromptKind
    {
        None = 0,
        Interact = 1,
        Duty = 2,
        CatchBell = 3,
        PassBell = 4,
        ExitBox = 5,
        LeavePerch = 6,
        RemoveBag = 7
    }

    public struct PromptInfo
    {
        public PromptKind Kind;
        public string Action;      // short verb shown after the key badge
        public string Detail;      // optional secondary line
        public Vec2 WorldPos;      // anchor (prop / human)
        public Vec2 GroundPos;     // ring position
        public float Height;       // world height for the floating label
        public float Radius;       // prop radius (ring size)
        public int PropId;
        public PropType PropType;
        public bool Highlight;     // true when the prompt is tied to a prop
    }

    /// <summary>
    /// Builds the local human's contextual interaction prompt from any IMatchView
    /// (works identically in practice, host and network-client modes).
    /// </summary>
    public static class PromptLogic
    {
        public static PromptInfo Build(IMatchView view, Cat human, bool touch)
        {
            PromptInfo info = default;
            info.PropId = -1;
            if (view == null || human == null || human.Dead) return info;

            float ir = view.Config.InteractRange;

            // 1) Incoming bell catch window
            if (human.BellCatchTimer > 0f && human.IncomingBellPropId >= 0)
            {
                info.Kind = PromptKind.CatchBell;
                info.Action = "接住铃铛！";
                info.Detail = human.BellCatchTimer.ToString("0.0") + "s";
                info.WorldPos = human.Pos;
                info.GroundPos = human.Pos;
                info.Height = 1.35f;
                info.Radius = 0.5f;
                return info;
            }

            // 2) In box
            if (human.State == CatState.InBox)
            {
                info.Kind = PromptKind.ExitBox;
                info.Action = "出箱";
                info.Detail = "方向键可推着纸箱慢慢挪";
                Prop box = human.UnderBoxId >= 0 && human.UnderBoxId < view.Props.Count ? view.Props[human.UnderBoxId] : null;
                Vec2 p = box != null ? box.Pos : human.Pos;
                info.WorldPos = p;
                info.GroundPos = p;
                info.Height = 1.15f;
                info.Radius = box != null ? box.Radius : 0.5f;
                info.PropId = box != null ? box.Id : -1;
                info.PropType = PropType.CardboardBox;
                info.Highlight = box != null;
                return info;
            }

            // 3) On a tree
            if (human.State == CatState.Perch)
            {
                info.Kind = PromptKind.LeavePerch;
                info.Action = "下树";
                Prop tree = human.PerchPropId >= 0 && human.PerchPropId < view.Props.Count ? view.Props[human.PerchPropId] : null;
                Vec2 p = tree != null ? tree.Pos : human.Pos;
                info.WorldPos = p;
                info.GroundPos = p;
                info.Height = 3.0f;
                info.Radius = tree != null ? tree.Radius : 0.45f;
                info.PropId = tree != null ? tree.Id : -1;
                info.PropType = PropType.Tree;
                info.Highlight = tree != null;
                return info;
            }

            // 4) Wearing a paper bag
            if (human.WearingBag)
            {
                info.Kind = PromptKind.RemoveBag;
                info.Action = "取下纸袋";
                info.Detail = "伪装中：远处 AI 认不出你";
                info.WorldPos = human.Pos;
                info.GroundPos = human.Pos;
                info.Height = 1.15f;
                info.Radius = 0.4f;
                return info;
            }

            // 5) Carrying the bell
            if (human.Carry == CarryKind.Bell)
            {
                Cat target = FindBellTarget(view, human);
                info.Kind = PromptKind.PassBell;
                if (target != null)
                {
                    info.Action = "把铃铛传给 " + target.Name;
                    info.Detail = "空中的铃铛要对方按互动接住";
                    info.WorldPos = target.Pos;
                    info.GroundPos = target.Pos;
                    info.Height = 1.25f;
                    info.Radius = 0.45f;
                }
                else
                {
                    info.Action = "原地丢下铃铛";
                    info.WorldPos = human.Pos;
                    info.GroundPos = human.Pos;
                    info.Height = 1.15f;
                    info.Radius = 0.4f;
                }
                return info;
            }

            // 6) Nearest interactable prop
            Prop best = null;
            float bestScore = float.MaxValue;
            float bestD = float.MaxValue;
            for (int i = 0; i < view.Props.Count; i++)
            {
                Prop p = view.Props[i];
                if (!p.IsInteractable) continue;
                if (p.Type == PropType.CardboardBox && (p.Broken || p.OccupantId >= 0)) continue;
                if (p.Type == PropType.FishStall && !p.Available) continue;
                float reach = ir + p.Radius;
                float d = Vec2.Distance(human.Pos, p.Pos);
                if (d > reach) continue;
                float score = d / Math.Max(0.2f, reach) + PropRules.Priority(p.Type) * 0.004f;
                if (score < bestScore || (Math.Abs(score - bestScore) < 0.0005f && d < bestD))
                {
                    bestScore = score;
                    bestD = d;
                    best = p;
                }
            }
            if (best != null)
            {
                info.Kind = PromptKind.Interact;
                info.PropId = best.Id;
                info.PropType = best.Type;
                info.WorldPos = best.Pos;
                info.GroundPos = best.Pos;
                info.Radius = best.Radius;
                info.Highlight = true;
                info.Height = PromptHeight(best.Type);
                info.Action = PromptAction(best);
                info.Detail = null;
                return info;
            }

            return info;
        }

        /// <summary>
        /// Rule duty hint (groom / nap) shown as its own banner; it uses the dedicated G key (or the 舔毛 touch button)
        /// so it never steals the E interact key from nearby props.
        /// </summary>
        public static PromptInfo BuildDuty(IMatchView view, Cat human)
        {
            PromptInfo info = default;
            info.PropId = -1;
            if (view == null || human == null || human.Dead) return info;
            if ((view.ActiveRule != RuleType.Grooming && view.ActiveRule != RuleType.Nap) || !human.GroomDutyActive) return info;
            info.Kind = PromptKind.Duty;
            info.Action = view.ActiveRule == RuleType.Nap ? "原地打盹" : "原地舔毛";
            info.Detail = "剩余 " + Math.Max(0f, human.GroomDutyTimer).ToString("0.0") + "s";
            info.WorldPos = human.Pos;
            info.GroundPos = human.Pos;
            info.Height = 1.15f;
            info.Radius = 0.4f;
            return info;
        }

        public static Cat FindBellTarget(IMatchView view, Cat thrower)
        {
            float range = view.Config.BellPassRange;
            float fx = (float)Math.Cos(thrower.Facing), fy = (float)Math.Sin(thrower.Facing);
            Cat best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < view.Cats.Count; i++)
            {
                Cat o = view.Cats[i];
                if (o == thrower || o.Dead || o.IsHidden || o.State == CatState.PlayDead || o.State == CatState.Perch) continue;
                if (o.Carry == CarryKind.Bell) continue;
                Vec2 to = o.Pos - thrower.Pos;
                float d = to.Length;
                if (d > range || d < 1e-3f) continue;
                float dot = (to.X * fx + to.Y * fy) / d;
                if (dot < -0.1f) continue;
                if (d < bestD) { bestD = d; best = o; }
            }
            return best;
        }

        public static string PromptAction(Prop p)
        {
            switch (p.Type)
            {
                case PropType.CardboardBox: return "钻纸箱躲藏";
                case PropType.FishStall: return "偷吃鱼 +3";
                case PropType.ScratchPost: return "磨爪子（锋利的爪）";
                case PropType.Bell: return "叼起铃铛";
                case PropType.FishSnack: return "吃小鱼干 +2";
                case PropType.Catnip: return "嗅猫薄荷（加速）";
                case PropType.FoodBowl: return "吃猫碗 +3";
                case PropType.VendingMachine: return "自动售货机";
                case PropType.PaperBag: return "套上纸袋（伪装）";
                case PropType.LampPost: return p.On ? "关灯（制造暗区）" : "开灯";
                case PropType.Bench: return "趴窝打盹（隐蔽）";
                case PropType.Tree: return "爬上树躲藏";
                case PropType.TrashCan: return "翻垃圾桶";
                case PropType.Rocket: return "发射火箭（召唤陨石）";
                case PropType.Frisbee: return "扔飞盘";
                case PropType.WaterGun: return "滋水枪（耐久 " + (int)p.Hp + "/6）";
                case PropType.Balloon: return "放飞气球（引开基米）";
                case PropType.MysteryButton: return "有一个按钮，按下去会怎么样呢";
                case PropType.Firecracker: return "点燃鞭炮箱（1.5 秒后爆炸，快跑！）";
                case PropType.ShockBox: return "拍一下电箱（电击附近的其他猫）";
                default: return "互动";
            }
        }

        public static float PromptHeight(PropType t)
        {
            switch (t)
            {
                case PropType.CardboardBox: return 1.05f;
                case PropType.FishStall: return 2.85f;
                case PropType.ScratchPost: return 2.0f;
                case PropType.Bell: return 0.85f;
                case PropType.FishSnack: return 0.8f;
                case PropType.Catnip: return 0.8f;
                case PropType.FoodBowl: return 0.85f;
                case PropType.VendingMachine: return 2.2f;
                case PropType.PaperBag: return 0.8f;
                case PropType.LampPost: return 3.05f;
                case PropType.Bench: return 1.25f;
                case PropType.Tree: return 2.95f;
                case PropType.TrashCan: return 1.05f;
                case PropType.Rocket: return 3.7f;
                case PropType.Frisbee: return 0.8f;
                case PropType.WaterGun: return 1.5f;
                case PropType.Balloon: return 1.9f;
                case PropType.MysteryButton: return 1.0f;
                case PropType.Firecracker: return 1.05f;
                case PropType.ShockBox: return 1.55f;
                default: return 1.2f;
            }
        }
    }
}

using MiniChess.Core.Capture;

namespace MiniChess.Client.UI
{
    /// <summary>점령 알림의 문구.</summary>
    public static class CaptureText
    {
        /// <summary>점령 보상 설명. 보상이 없으면 "NO REWARD", 모르는 종류면 보상 Id.</summary>
        public static string Reward(CaptureReward reward)
        {
            switch (reward)
            {
                case null: return "NO REWARD";
                case ShieldReward shield: return shield.Regenerates
                    ? $"SHIELD {shield.Amount} (ALL UNITS, REFILL EVERY TURN)"
                    : $"SHIELD +{shield.Amount} (ALL UNITS)";
                case BasicAttackStatusReward status: return $"BASIC ATTACK + {status.Status.Id}";
                default: return reward.Id;
            }
        }
    }
}

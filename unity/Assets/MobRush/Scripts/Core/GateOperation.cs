using UnityEngine;

namespace MobRush
{
    public enum GateOperation
    {
        Add,
        Subtract,
        Multiply,
        Divide
    }

    /// <summary>Exact integer gate math + display formatting. Count is always clamped to &gt;= 0.</summary>
    public static class GateMath
    {
        public static int Apply(int count, GateOperation op, int value)
        {
            switch (op)
            {
                case GateOperation.Add:
                    return Mathf.Max(0, count + value);
                case GateOperation.Subtract:
                    return Mathf.Max(0, count - value);
                case GateOperation.Multiply:
                    return Mathf.Max(0, count * value);
                case GateOperation.Divide:
                    return value <= 0 ? 0 : Mathf.Max(0, count / Mathf.Max(1, value));
                default:
                    return count;
            }
        }

        public static bool IsBeneficial(int count, GateOperation op, int value)
        {
            return Apply(count, op, value) > count;
        }

        /// <summary>+20 / -15 / x2 / /2 — used for gate labels and floating popups.</summary>
        public static string Format(GateOperation op, int value)
        {
            switch (op)
            {
                case GateOperation.Add:
                    return value >= 0 ? "+" + value : value.ToString();
                case GateOperation.Subtract:
                    return "-" + Mathf.Abs(value);
                case GateOperation.Multiply:
                    return "x" + value;
                case GateOperation.Divide:
                    return "/" + value;
                default:
                    return value.ToString();
            }
        }
    }
}

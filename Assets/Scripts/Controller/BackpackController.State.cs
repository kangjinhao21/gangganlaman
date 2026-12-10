using System;
using System.Collections.Generic;
using UnityEngine;

// 保存旧版 B 侧信息道具接口的独立状态，不改写 A 侧正式阅读额度。
public partial class BackpackController
{
    [Serializable]
    public sealed class EffectCharge
    {
        public string itemName;
        public int left;
        public bool daily;
    }

    [Serializable]
    public sealed class EffectSnapshot
    {
        public int version;
        public List<EffectCharge> charges;
        public bool mailWaitReduced;
        public bool accuracyBoosted;
    }

    public string CaptureEffectState()
    {
        var state = new EffectSnapshot
        {
            version = 1,
            charges = new List<EffectCharge>(),
            mailWaitReduced = mailWaitReduced,
            accuracyBoosted = accuracyBoosted
        };
        var names = new List<string>(infoCharges.Keys);
        names.Sort(StringComparer.Ordinal);
        foreach (var name in names)
        {
            state.charges.Add(new EffectCharge
            {
                itemName = name,
                left = infoCharges[name],
                daily = dailyCharges.Contains(name)
            });
        }
        return JsonUtility.ToJson(state);
    }

    private static bool TryReadEffectState(string json, out EffectSnapshot state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            var parsed = JsonUtility.FromJson<EffectSnapshot>(json);
            if (parsed == null || parsed.version != 1 || parsed.charges == null)
                return false;

            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var charge in parsed.charges)
            {
                if (charge == null || string.IsNullOrWhiteSpace(charge.itemName) ||
                    !names.Add(charge.itemName) || charge.left < 1 || charge.left > 2)
                    return false;
            }
            state = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool ValidateEffectState(string json)
    {
        return TryReadEffectState(json, out _);
    }

    public bool TryRestoreEffectState(string json)
    {
        if (!TryReadEffectState(json, out var state)) return false;
        infoCharges.Clear();
        dailyCharges.Clear();
        foreach (var charge in state.charges)
        {
            infoCharges.Add(charge.itemName, charge.left);
            if (charge.daily) dailyCharges.Add(charge.itemName);
        }
        mailWaitReduced = state.mailWaitReduced;
        accuracyBoosted = state.accuracyBoosted;
        return true;
    }
}

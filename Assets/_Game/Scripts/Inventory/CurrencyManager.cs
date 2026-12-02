using System;
using UnityEngine;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Manages ZEN, Gems, and Arkon Coins with automatic UI notification and persistence support.
    /// </summary>
    public class CurrencyManager : MonoBehaviour
    {
        public static CurrencyManager Instance { get; private set; }

        public long Zen { get; private set; } = 12500;
        public int Gems { get; private set; } = 0;
        public int ArkonCoins { get; private set; } = 0;

        public event Action OnCurrenciesChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        public void SetCurrencies(long zen, int gems, int arkonCoins)
        {
            Zen = System.Math.Max(0L, zen);
            Gems = Mathf.Max(0, gems);
            ArkonCoins = Mathf.Max(0, arkonCoins);
            OnCurrenciesChanged?.Invoke();
        }

        public void AddZen(long amount)
        {
            Zen = System.Math.Max(0L, Zen + amount);
            OnCurrenciesChanged?.Invoke();
        }

        public bool SpendZen(long amount)
        {
            if (amount <= 0 || Zen < amount) return false;
            Zen -= amount;
            OnCurrenciesChanged?.Invoke();
            return true;
        }

        public void AddGems(int amount)
        {
            Gems = Mathf.Max(0, Gems + amount);
            OnCurrenciesChanged?.Invoke();
        }

        public void AddArkonCoins(int amount)
        {
            ArkonCoins = Mathf.Max(0, ArkonCoins + amount);
            OnCurrenciesChanged?.Invoke();
        }
    }
}

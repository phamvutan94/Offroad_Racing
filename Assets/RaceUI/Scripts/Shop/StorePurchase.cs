using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Real-money purchases. For now a test purchase: in the Editor and development builds a "TEST PURCHASE" dialog
    /// confirms it and nothing is charged; release builds say the store is not available yet.
    /// When the store products exist, Unity IAP (Ant Colony's Core IAPManager) plugs in here: Buy() starts the store
    /// purchase and calls done(true) when the store confirms it.
    /// </summary>
    public static class StorePurchase
    {
        public static bool TestMode => Application.isEditor || Debug.isDebugBuild;

        public static void Buy(UIDialog dialog, string productId, string title, string price, Action<bool> done)
        {
            if (!TestMode)
            {
                dialog.ShowInfo("STORE UNAVAILABLE", "Purchases are not available yet. Please try again later.");
                done(false);
                return;
            }
            dialog.Show("TEST PURCHASE", title + " for " + price + "\nNo money is charged in test builds.", "BUY " + price, () =>
            {
                GameAnalytics.Purchase(productId, price, true);
                done(true);
            });
        }
    }
}

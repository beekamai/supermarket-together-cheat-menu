using HarmonyLib;
using StarterAssets;

namespace BoxRecycler
{
    /// <summary>
    /// Бесконечная коробка: Harmony-postfix на Data_Container.AddItemToRow.
    /// Содержимое коробки в руках хранится в PlayerNetwork.extraParameter2 (счётчик),
    /// extraParameter1 (productID), equippedItem==1 (коробка). При раскладке игра
    /// делает extraParameter2-- локально — после штатной раскладки восстанавливаем максимум.
    /// Тоггл статический, потому что патч не имеет доступа к инстансу плагина.
    /// </summary>
    [HarmonyPatch(typeof(Data_Container), "AddItemToRow")]
    internal static class InfiniteBoxPatch
    {
        internal static bool Enabled;

        [HarmonyPostfix]
        private static void Postfix(int containerNumber, int productIDToAdd)
        {
            if (!Enabled) return;

            var fpc = FirstPersonController.Instance;
            if (fpc == null) return;
            var pn = fpc.GetComponent<PlayerNetwork>();
            if (pn == null) return;

            /* только если в руках коробка с тем же товаром, что раскладываем */
            if (pn.equippedItem != 1 || pn.extraParameter1 != productIDToAdd) return;

            var pl = ProductListing.Instance;
            int max = 25;
            if (pl != null && pl.productsData != null && productIDToAdd >= 0 && productIDToAdd < pl.productsData.Length)
            {
                var pd = pl.productsData[productIDToAdd];
                if (pd != null && pd.maxItemsPerBox > 0) max = pd.maxItemsPerBox;
            }
            pn.extraParameter2 = max;
        }
    }
}

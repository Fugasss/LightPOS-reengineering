using NickAc.ModernUIDoneRight.Controls;

namespace NickAc.LightPOS.Frontend.Controls
{
    /// <summary>A catalogue button that remembers which product it stands for.</summary>
    public class ModernProductButton : ModernButton
    {
        public ModernProductButton(int productId)
        {
            ProductId = productId;
            ForeColor = ColorScheme.ForegroundColor;
        }

        public int ProductId { get; }
    }
}

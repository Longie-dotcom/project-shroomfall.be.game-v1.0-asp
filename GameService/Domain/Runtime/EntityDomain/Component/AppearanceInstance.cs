using Contract.Common;
using Domain.Abstraction;

namespace Domain.Runtime.EntityDomain.Component
{
    public class AppearanceInstance : ComponentInstance
    {
        #region Attributes
        #endregion

        #region Properties
        public string SkinID { get; private set; } = string.Empty;
        public HSV SkinColor { get; private set; } = new HSV();

        // Optional layers drawn over the skin; empty means none
        public string HairID { get; private set; } = string.Empty;
        public string ShirtID { get; private set; } = string.Empty;
        public string PantID { get; private set; } = string.Empty;
        public string ShoeID { get; private set; } = string.Empty;
        public string AccessoryID { get; private set; } = string.Empty;
        #endregion

        public AppearanceInstance(
            Guid definitionId,
            string skinId,
            HSV skinColor) : base(definitionId)
        {
            SkinID = skinId;
            SkinColor = skinColor;
        }

        #region Methods
        public void UpdateSkinColor(
            HSV skinColor)
        {
            SkinColor = skinColor;
        }

        public void UpdateLayers(
            string? hairId,
            string? shirtId,
            string? pantId,
            string? shoeId,
            string? accessoryId)
        {
            HairID = hairId ?? string.Empty;
            ShirtID = shirtId ?? string.Empty;
            PantID = pantId ?? string.Empty;
            ShoeID = shoeId ?? string.Empty;
            AccessoryID = accessoryId ?? string.Empty;
        }
        #endregion
    }
}
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class CategoryRuleDefinition
    {
        public CategoryProfileType ProfileType { get; set; }
        public string ProfileName { get; set; } = string.Empty;
        public decimal MinMarginPercent { get; set; }
        public decimal TargetMarginPercent { get; set; }
        public decimal HighMarginPercent { get; set; }
        public bool ForceFlatRupeeBadges { get; set; }
        public bool AllowPercentageBadges { get; set; }
        public bool EnableEveningClearanceSale { get; set; }
        public bool EnableWeightDeliveryCheck { get; set; }
    }

    public enum MarginHealthStatus
    {
        Healthy = 1,          // 🟢 Green
        LowMarginWarning = 2, // 🟡 Yellow
        BelowCostDanger = 3    // 🔴 Red
    }

    public static class CategoryRuleResolver
    {
        public static CategoryRuleDefinition GetRules(CategoryProfileType profileType)
        {
            return profileType switch
            {
                CategoryProfileType.FreshDairy => new CategoryRuleDefinition
                {
                    ProfileType = CategoryProfileType.FreshDairy,
                    ProfileName = "Fresh Dairy & Bakery",
                    MinMarginPercent = 5.0m,
                    TargetMarginPercent = 8.0m,
                    HighMarginPercent = 15.0m,
                    ForceFlatRupeeBadges = false,
                    AllowPercentageBadges = false,
                    EnableEveningClearanceSale = true,
                    EnableWeightDeliveryCheck = false
                },
                CategoryProfileType.EdibleOils => new CategoryRuleDefinition
                {
                    ProfileType = CategoryProfileType.EdibleOils,
                    ProfileName = "Edible Oils & Ghee",
                    MinMarginPercent = 2.0m,
                    TargetMarginPercent = 5.0m,
                    HighMarginPercent = 10.0m,
                    ForceFlatRupeeBadges = true,
                    AllowPercentageBadges = false,
                    EnableEveningClearanceSale = false,
                    EnableWeightDeliveryCheck = true
                },
                CategoryProfileType.DryStaples => new CategoryRuleDefinition
                {
                    ProfileType = CategoryProfileType.DryStaples,
                    ProfileName = "Dry Staples & Grains",
                    MinMarginPercent = 3.0m,
                    TargetMarginPercent = 6.0m,
                    HighMarginPercent = 12.0m,
                    ForceFlatRupeeBadges = true,
                    AllowPercentageBadges = false,
                    EnableEveningClearanceSale = false,
                    EnableWeightDeliveryCheck = true
                },
                CategoryProfileType.PersonalCare => new CategoryRuleDefinition
                {
                    ProfileType = CategoryProfileType.PersonalCare,
                    ProfileName = "Personal Care & Beauty",
                    MinMarginPercent = 15.0m,
                    TargetMarginPercent = 25.0m,
                    HighMarginPercent = 40.0m,
                    ForceFlatRupeeBadges = false,
                    AllowPercentageBadges = true,
                    EnableEveningClearanceSale = false,
                    EnableWeightDeliveryCheck = false
                },
                CategoryProfileType.HouseholdCleaning => new CategoryRuleDefinition
                {
                    ProfileType = CategoryProfileType.HouseholdCleaning,
                    ProfileName = "Household & Cleaning",
                    MinMarginPercent = 12.0m,
                    TargetMarginPercent = 20.0m,
                    HighMarginPercent = 30.0m,
                    ForceFlatRupeeBadges = false,
                    AllowPercentageBadges = true,
                    EnableEveningClearanceSale = false,
                    EnableWeightDeliveryCheck = false
                },
                CategoryProfileType.FreshProduce => new CategoryRuleDefinition
                {
                    ProfileType = CategoryProfileType.FreshProduce,
                    ProfileName = "Fresh Fruits & Vegetables",
                    MinMarginPercent = 20.0m,
                    TargetMarginPercent = 35.0m,
                    HighMarginPercent = 50.0m,
                    ForceFlatRupeeBadges = false,
                    AllowPercentageBadges = true,
                    EnableEveningClearanceSale = true,
                    EnableWeightDeliveryCheck = false
                },
                _ => new CategoryRuleDefinition
                {
                    ProfileType = CategoryProfileType.DefaultGeneralFMCG,
                    ProfileName = "General FMCG",
                    MinMarginPercent = 5.0m,
                    TargetMarginPercent = 10.0m,
                    HighMarginPercent = 20.0m,
                    ForceFlatRupeeBadges = false,
                    AllowPercentageBadges = true,
                    EnableEveningClearanceSale = false,
                    EnableWeightDeliveryCheck = false
                }
            };
        }

        public static MarginHealthStatus EvaluateMarginHealth(decimal costPrice, decimal sellingPrice, decimal minMarginFloor)
        {
            if (costPrice <= 0 || sellingPrice <= 0) return MarginHealthStatus.Healthy;
            if (sellingPrice < costPrice) return MarginHealthStatus.BelowCostDanger;

            decimal marginPercent = ((sellingPrice - costPrice) / sellingPrice) * 100m;
            if (marginPercent < minMarginFloor) return MarginHealthStatus.LowMarginWarning;

            return MarginHealthStatus.Healthy;
        }

        public static CategoryProfileType AutoDetectFromTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return CategoryProfileType.DefaultGeneralFMCG;
            string t = title.ToLowerInvariant();

            if (t.Contains("milk") || t.Contains("doodh") || t.Contains("curd") || t.Contains("taaza") || t.Contains("paneer") || t.Contains("butter"))
                return CategoryProfileType.FreshDairy;

            if (t.Contains("oil") || t.Contains("tel") || t.Contains("ghee") || t.Contains("sunflower") || t.Contains("mustard"))
                return CategoryProfileType.EdibleOils;

            if (t.Contains("atta") || t.Contains("rice") || t.Contains("sugar") || t.Contains("dal") || t.Contains("flour") || t.Contains("wheat"))
                return CategoryProfileType.DryStaples;

            if (t.Contains("shampoo") || t.Contains("soap") || t.Contains("paste") || t.Contains("cream") || t.Contains("lotion"))
                return CategoryProfileType.PersonalCare;

            return CategoryProfileType.DefaultGeneralFMCG;
        }
    }
}

using System;
using System.Collections.Generic;

namespace Ignition
{
    class ModuleIgnitionTankController : ModuleIgnitionController, IPartMassModifier, IPartCostModifier
    {
        [KSPField(isPersistant = true)]
        public double volume = 0;
        [KSPField(isPersistant = true)]
        private double PreviousVolume = 0;
        private double VolumeScaled => GetScale(VolumeScaleExponent) * volume;
        private double VolumeResolution => 1e-5 * VolumeScaled;

        [KSPField(isPersistant = true)]
        public double TankDensityMultiplier = -1;
        [KSPField(isPersistant = true)]
        public double TankDensityExponent = -1;
        [KSPField(isPersistant = true)]
        public double TankDensityRoundingFactor = -1;

        [KSPField(isPersistant = true)]
        public double addedMass = 0;

        [KSPField(isPersistant = true)]
        public double currentAddedMass = 0;
        public float GetModuleMass(float baseMass, ModifierStagingSituation situation) => (float)currentAddedMass;
        public ModifierChangeWhen GetModuleMassChangeWhen() => ModifierChangeWhen.CONSTANTLY;

        [KSPField(isPersistant = true)]
        public double addedCost = 0;

        [KSPField(isPersistant = true)]
        public double currentAddedCost = 0;
        public float GetModuleCost(float baseCost, ModifierStagingSituation situation) => (float)currentAddedCost;
        public ModifierChangeWhen GetModuleCostChangeWhen() => ModifierChangeWhen.CONSTANTLY;

        [KSPField(guiName = "<b>Resources</b>")]
        [UI_Label(scene = UI_Scene.All)]
        public string ResourcesString = "";

        Dictionary<string, PartResource> PreviousResources = new Dictionary<string, PartResource>();

        public override void OnStart(StartState state)
        {
            var settingsNodes = GameDatabase.Instance.GetConfigNodes("IgnitionSettings");
            if (settingsNodes.Length > 0)
            {
                var settings = new IgnitionSettings(settingsNodes[0]);
                if (TankDensityMultiplier < 0) TankDensityMultiplier = settings.TankDensityMultiplier;
                if (TankDensityExponent < 0) TankDensityExponent = settings.TankDensityExponent;
                if (TankDensityRoundingFactor < 0) TankDensityRoundingFactor = settings.TankDensityRoundingFactor;
            }

            UpdatePropellantConfigs();
            RemoveZeroResources();
        }

        protected override void SetInfoStrings()
        {
            bool isActive = DisplayGuiStrings();
            Fields["ResourcesString"].guiActiveEditor = isActive;
            Fields["ResourcesString"].guiActive = isActive;

            if (!isActive) return;

            ResourcesString = PropellantConfigUtils.GetPropellantRatiosString(PropellantConfigCurrent.Propellants);
        }

        private void RemoveZeroResources()
        {
            var resourcesToRemove = new List<string>();
            foreach (var resource in part.Resources)
            {
                if (resource.maxAmount < VolumeResolution) resourcesToRemove.Add(resource.resourceName);
            }
            foreach (var resourceName in resourcesToRemove) part.RemoveResource(resourceName);
        }

        private void AddOrRemoveResource(string resourceName, double volumeFraction, double tankDensity, bool addNotRemove)
        {
            var resourceDefinition = PartResourceLibrary.Instance.GetDefinition(resourceName);

            var addedVolume = addNotRemove ? VolumeScaled : -PreviousVolume;
            addedVolume *= volumeFraction;

            var addedMaxAmount = addedVolume / PropellantConfigUtils.GetUnitVolume(resourceName);

            if (addNotRemove)
            {
                // Set unscaled values because TweakScale will handle them afterwards
                currentAddedMass += addedVolume * tankDensity / GetScale(MassScaleExponent);
                currentAddedCost += addedMaxAmount * resourceDefinition.unitCost / GetScale(CostScaleExponent);
                PreviousVolume = VolumeScaled;
            }

            var totalMaxAmount = addedMaxAmount;
            if (part.Resources.Contains(resourceName)) totalMaxAmount += part.Resources.Get(resourceName).maxAmount;
            if (totalMaxAmount < VolumeResolution)
            {
                part.RemoveResource(resourceName);
                return;
            }

            var totalAmount = totalMaxAmount;
            if (PreviousResources.ContainsKey(resourceName))
            {
                var previousResource = PreviousResources[resourceName];
                if (previousResource.amount < previousResource.maxAmount - VolumeResolution) totalAmount = previousResource.amount;
            }
            if (totalAmount > totalMaxAmount) totalAmount = totalMaxAmount;
            if (totalAmount < VolumeResolution) totalAmount = 0;

            var resourceNode = new ConfigNode();
            resourceNode.name = "RESOURCE";
            resourceNode.AddValue("name", resourceName);
            resourceNode.AddValue("amount", totalAmount);
            resourceNode.AddValue("maxAmount", totalMaxAmount);
            part.SetResource(resourceNode);
        }

        public double GetCurrentTankDensity()
        {
            var tankDensity = 0.0;
            if (PropellantConfigCurrent is PropellantConfig propellantConfig) tankDensity = GetPropellantTankDensity(propellantConfig);
            else if (PropellantConfigCurrent is PropellantCombinationConfig propellantCombinationConfig)
            {
                foreach (var propellant in propellantCombinationConfig.Propellants)
                {
                    if (propellant.ignoreForIsp) continue;

                    tankDensity += GetPropellantTankDensity(propellantCombinationConfig.PropellantConfigs[propellant.name]) * propellant.ratio / propellantCombinationConfig.TotalPropellantRatio;
                }
            }

            return tankDensity;
        }

        public double GetPropellantTankDensity(PropellantConfig propellant)
        {
            if (propellant.TankDensity > 0) return propellant.TankDensity;
            return ComputeTankDensity(PropellantConfigUtils.GetResourceDensity(propellant.ResourceName));
        }

        public double ComputeTankDensity(double propellantDensity)
        {
            return Math.Round(TankDensityMultiplier * Math.Pow(1000 * propellantDensity, TankDensityExponent) / TankDensityRoundingFactor) * TankDensityRoundingFactor / 1000;
        }

        private void AddOrRemoveConfiguredPropellant(bool addNotRemove)
        {
            currentAddedMass = addedMass;
            currentAddedCost = addedCost;

            if (PropellantConfigCurrent is null || PropellantConfigCurrent.Propellants.Count == 0)
            {
                currentAddedMass += VolumeScaled * ComputeTankDensity(0.001) / GetScale(MassScaleExponent);
            }
            else
            {
                var totalRatio = 0.0;
                foreach (var propellant in PropellantConfigCurrent.Propellants) totalRatio += propellant.ratio;
                foreach (var propellant in PropellantConfigCurrent.Propellants) AddOrRemoveResource(propellant.name, propellant.ratio / totalRatio, GetCurrentTankDensity(), addNotRemove);
            }
        }

        public override void UnapplyPropellantConfig()
        {
            PreviousResources = new Dictionary<string, PartResource>();
            foreach (var partResource in part.Resources) PreviousResources[partResource.resourceName] = partResource;

            AddOrRemoveConfiguredPropellant(false);
        }

        public override void ApplyPropellantConfig()
        {
            AddOrRemoveConfiguredPropellant(true);
            RemoveZeroResources();
        }

        public override bool ShouldUpdateAndApply()
        {
            return HighLogic.LoadedSceneIsEditor;
        }

        public override string GetInfo()
        {
            return "<b>Volume: </b>" + KSPUtil.LocalizeNumber(volume, "F1") + " L";
        }

        public override string GetModuleDisplayName()
        {
            return "Propellant tank";
        }
    }
}
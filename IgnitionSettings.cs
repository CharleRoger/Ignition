namespace Ignition
{
    public class IgnitionSettings
    {
        public double TankDensityMultiplier { get; private set; } = 0.125;
        public double TankDensityExponent { get; private set; } = 0.8;
        public double TankDensityRoundingFactor { get; private set; } = 0.0025;

        public IgnitionSettings(ConfigNode node)
        {
            if (node.HasValue("TankDensityMultiplier")) TankDensityMultiplier = double.Parse(node.GetValue("TankDensityMultiplier"));
            if (node.HasValue("TankDensityExponent")) TankDensityExponent = double.Parse(node.GetValue("TankDensityExponent"));
            if (node.HasValue("TankDensityRoundingFactor")) TankDensityRoundingFactor = double.Parse(node.GetValue("TankDensityRoundingFactor"));
        }
    }
}
#if NET10_0_OR_GREATER
using Newtonsoft.Json;
using Fast = EngineeringUnits.Fast;

namespace SharpFluids
{
    /// <summary>
    /// A <see cref="Fluid"/> whose properties are EngineeringUnits.Fast quantities (<c>Pressure?</c>, <c>Temperature?</c>, ...). They are null exactly when
    /// the EngineeringUnits ones are: before the first update, after <see cref="Fluid.SetValuesToNull"/>, <see cref="SurfaceTension"/> outside two-phase,
    /// a <see cref="MassFlow"/> that was never set. Null carries through arithmetic, so a result built on a missing value is null too.<br></br>
    /// The Update methods also take nullable Fast quantities - a null input skips the update, as in <see cref="Fluid"/>.<br></br>
    /// <br>Exemple:</br>
    /// <br><c><see cref="FastFluid"/> Water = <see langword="new"/> <see cref="FastFluid"/>(<see cref="FluidList.Water"/>);</c></br>
    /// <br><c>Water.UpdatePT(EngineeringUnits.Fast.Pressure.FromBar(1.013), EngineeringUnits.Fast.Temperature.FromDegreeCelsius(13));</c></br>
    /// <br><c>Power? Q = Water.MassFlow * (Water.Enthalpy - hIn); // null until MassFlow is set</c></br>
    /// </summary>
    // The state is still kept in the EngineeringUnits properties of Fluid. These hide them (new) and convert at the boundary (ToFast/ToClassic, null stays
    // null), so the Fluid underneath - its updates, Copy, Clone and its JSON - behaves exactly as before. That is also why every property here is
    // [JsonIgnore]: the Fluid properties are the ones serialized, and the JSON keeps its names. Code that sees the object as a Fluid (SharpFluids itself)
    // still gets the EngineeringUnits properties. Inside this class the simple names Pressure, Temperature, ... are these properties, so the types are
    // written through the Fast alias.
    public class FastFluid : Fluid
    {
        /// <summary>Create an empty <see cref="FastFluid"/> that does not have a fluid type!</summary>
        public FastFluid() { }

        /// <summary>Create a <see cref="FastFluid"/> with a fluid type!</summary>
        public FastFluid(MediaType Media) : base(Media) { }

        /// <summary>Create a <see cref="FastFluid"/> with a fluid type!</summary>
        public FastFluid(FluidList Type) : base(Type) { }

        // ---- The condition. Settable, as in Fluid: a solver carries a known value on a stream by setting it ----

        /// <summary>Get the Temperature of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Temperature? Temperature { get => base.Temperature?.ToFast(); set => base.Temperature = value?.ToClassic(); }

        /// <summary>Get the freezing Temperature of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Temperature? T_freeze { get => base.T_freeze?.ToFast(); set => base.T_freeze = value?.ToClassic(); }

        /// <summary>Get the Pressure of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Pressure? Pressure { get => base.Pressure?.ToFast(); set => base.Pressure = value?.ToClassic(); }

        /// <summary>Get the Enthalpy (H) of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.SpecificEnergy? Enthalpy { get => base.Enthalpy?.ToFast(); set => base.Enthalpy = value?.ToClassic(); }

        /// <summary>Get the Entropy (S) of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.SpecificEntropy? Entropy { get => base.Entropy?.ToFast(); set => base.Entropy = value?.ToClassic(); }

        /// <summary>
        /// Set the MassFlow of the <see cref="Fluid"/>. Null until it is set - the library never changes it.
        /// <br>You can choose between using MassFlow or <see cref="Mass"/> when defining a fluid, not both.</br>
        /// </summary>
        [JsonIgnore] public new Fast.MassFlow? MassFlow { get => base.MassFlow?.ToFast(); set => base.MassFlow = value?.ToClassic(); }

        /// <summary>
        /// Set the Mass of the <see cref="Fluid"/>. Null until it is set - the library never changes it.
        /// <br>You can choose between using <see cref="MassFlow"/> or Mass when defining a fluid, not both.</br>
        /// </summary>
        [JsonIgnore] public new Fast.Mass? Mass { get => base.Mass?.ToFast(); set => base.Mass = value?.ToClassic(); }

        // ---- Set by the updates ----

        /// <summary>Get the Density (RHO) of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Density? Density { get => base.Density?.ToFast(); protected set => base.Density = value?.ToClassic(); }

        /// <summary>Get the DynamicViscosity of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.DynamicViscosity? DynamicViscosity { get => base.DynamicViscosity?.ToFast(); protected set => base.DynamicViscosity = value?.ToClassic(); }

        /// <summary>Get the ThermalConductivity of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.ThermalConductivity? Conductivity { get => base.Conductivity?.ToFast(); protected set => base.Conductivity = value?.ToClassic(); }

        /// <summary>Get the Cp (heat capacity at constant pressure) of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.SpecificEntropy? Cp { get => base.Cp?.ToFast(); protected set => base.Cp = value?.ToClassic(); }

        /// <summary>Get the Cv (heat capacity at constant volume) of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.SpecificEntropy? Cv { get => base.Cv?.ToFast(); protected set => base.Cv = value?.ToClassic(); }

        /// <summary>Get the Speed of Sound of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Speed? SoundSpeed { get => base.SoundSpeed?.ToFast(); protected set => base.SoundSpeed = value?.ToClassic(); }

        /// <summary>Get the Surface Tension of the <see cref="Fluid"/>. Only two-phase has one - null otherwise.</summary>
        [JsonIgnore] public new Fast.ForcePerLength? SurfaceTension { get => base.SurfaceTension?.ToFast(); protected set => base.SurfaceTension = value?.ToClassic(); }

        /// <summary>Get the MolarMass of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.MolarMass? MolarMass { get => base.MolarMass?.ToFast(); protected set => base.MolarMass = value?.ToClassic(); }

        /// <summary>Get the Internal Energy of the <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.SpecificEnergy? InternalEnergy { get => base.InternalEnergy?.ToFast(); protected set => base.InternalEnergy = value?.ToClassic(); }

        // ---- Limits and the critical point. Null where the fluid has none (fx the critical point of an incompressible) ----

        /// <summary>This library's maximum Temperature for the selected <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Temperature? LimitTemperatureMax { get => base.LimitTemperatureMax?.ToFast(); protected set => base.LimitTemperatureMax = value?.ToClassic(); }

        /// <summary>This library's minimum Temperature for the selected <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Temperature? LimitTemperatureMin { get => base.LimitTemperatureMin?.ToFast(); protected set => base.LimitTemperatureMin = value?.ToClassic(); }

        /// <summary>Temperature at the critical point for the selected <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Temperature? CriticalTemperature { get => base.CriticalTemperature?.ToFast(); protected set => base.CriticalTemperature = value?.ToClassic(); }

        /// <summary>Pressure at the critical point for the selected <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Pressure? CriticalPressure { get => base.CriticalPressure?.ToFast(); protected set => base.CriticalPressure = value?.ToClassic(); }

        /// <summary>This library's minimum Pressure for the selected <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Pressure? LimitPressureMin { get => base.LimitPressureMin?.ToFast(); protected set => base.LimitPressureMin = value?.ToClassic(); }

        /// <summary>This library's maximum Pressure for the selected <see cref="Fluid"/>.</summary>
        [JsonIgnore] public new Fast.Pressure? LimitPressureMax { get => base.LimitPressureMax?.ToFast(); protected set => base.LimitPressureMax = value?.ToClassic(); }

        // ---- Computed on demand, from the Fluid underneath ----

        /// <summary>
        /// Get the Saturation temperature of the <see cref="Fluid"/> at its <see cref="Pressure"/>. Null when there is no Pressure.
        /// <br>Beware: above the critical pressure this is the Saturation temperature AT the critical pressure!</br>
        /// </summary>
        [JsonIgnore] public new Fast.Temperature? Tsat => base.Tsat?.ToFast();

        /// <summary>The gas part of the <see cref="MassFlow"/>. Null when there is no MassFlow.</summary>
        [JsonIgnore] public new Fast.MassFlow? GasMassFlow => base.GasMassFlow?.ToFast();

        /// <summary>The liquid part of the <see cref="MassFlow"/>. Null when there is no MassFlow.</summary>
        [JsonIgnore] public new Fast.MassFlow? LiquidMassFlow => base.LiquidMassFlow?.ToFast();

        /// <summary>The Density of the saturated gas when two-phase, otherwise the <see cref="Density"/>.</summary>
        [JsonIgnore] public new Fast.Density? GasDensity => base.GasDensity?.ToFast();

        /// <summary>The Density of the saturated liquid when two-phase, otherwise the <see cref="Density"/>.</summary>
        [JsonIgnore] public new Fast.Density? LiquidDensity => base.LiquidDensity?.ToFast();

        /// <summary>Get the Volume of the <see cref="Fluid"/>. This can ONLY be used when the <see cref="Mass"/> is set.</summary>
        [JsonIgnore] public new Fast.Volume? Volume => base.Volume?.ToFast();

        /// <summary>Get the VolumeFlow of the <see cref="Fluid"/>. Null until the <see cref="MassFlow"/> is set and the fluid has a <see cref="Density"/>.</summary>
        [JsonIgnore] public new Fast.VolumeFlow? VolumeFlow => base.VolumeFlow?.ToFast();

        /// <summary>Get Saturation Temperature from a given Pressure using the type of <see cref="Fluid"/> (EngineeringUnits.Fast). Null in, null out.</summary>
        public Fast.Temperature? GetSatTemperature(Fast.Pressure? FromThisPressure) => base.GetSatTemperature(FromThisPressure?.ToClassic())?.ToFast();

        /// <summary>Get Saturation Pressure from a given Temperature using the type of <see cref="Fluid"/> (EngineeringUnits.Fast). Null in, null out.</summary>
        public Fast.Pressure? GetSatPressure(Fast.Temperature? FromThisTemperature) => base.GetSatPressure(FromThisTemperature?.ToClassic())?.ToFast();

        // ---- Update with nullable Fast inputs: a null input skips the update, as in the EngineeringUnits overloads ----
        // They forward to the (virtual) Fast overloads of Fluid, so Ammonia still goes through EngineeringFluids and an override in a subclass still runs.
        // Through ((Fluid)this) on purpose: a method declared here hides the base overloads from a plain call, which would come straight back here.
        // Being declared here they also win for EngineeringUnits arguments (implicit EngineeringUnits -> Fast), so on a FastFluid every update takes the Fast path.

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Density and the Entropy. A null input skips the update.</summary>
        public void UpdateDS(Fast.Density? density, Fast.SpecificEntropy? entropy)
        {
            if (density is null || entropy is null)
                return;

            ((Fluid)this).UpdateDS(density.Value, entropy.Value);
        }

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Density and the Pressure. A null input skips the update.</summary>
        public void UpdateDP(Fast.Density? density, Fast.Pressure? pressure)
        {
            if (density is null || pressure is null)
                return;

            ((Fluid)this).UpdateDP(density.Value, pressure.Value);
        }

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Density and the Temperature. A null input skips the update.</summary>
        public void UpdateDT(Fast.Density? density, Fast.Temperature? temperature)
        {
            if (density is null || temperature is null)
                return;

            ((Fluid)this).UpdateDT(density.Value, temperature.Value);
        }

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Density and the Enthalpy. A null input skips the update.</summary>
        public void UpdateDH(Fast.Density? density, Fast.SpecificEnergy? enthalpy)
        {
            if (density is null || enthalpy is null)
                return;

            ((Fluid)this).UpdateDH(density.Value, enthalpy.Value);
        }

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Pressure and the Temperature. A null input skips the update.</summary>
        public void UpdatePT(Fast.Pressure? pressure, Fast.Temperature? temperature, Fast.Ratio? RepeatTolerance = null)
        {
            if (pressure is null || temperature is null)
                return;

            ((Fluid)this).UpdatePT(pressure.Value, temperature.Value, RepeatTolerance);
        }

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Quality and the Temperature. A null input skips the update.</summary>
        public void UpdateXT(double quality, Fast.Temperature? temperature, double? RepeatTolerance = null)
        {
            if (temperature is null)
                return;

            ((Fluid)this).UpdateXT(quality, temperature.Value, RepeatTolerance);
        }

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Pressure and the Entropy. A null input skips the update.</summary>
        public void UpdatePS(Fast.Pressure? pressure, Fast.SpecificEntropy? entropy, Fast.Ratio? RepeatTolerance = null)
        {
            if (pressure is null || entropy is null)
                return;

            ((Fluid)this).UpdatePS(pressure.Value, entropy.Value, RepeatTolerance);
        }

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Pressure and the Enthalpy. A null input skips the update.</summary>
        public void UpdatePH(Fast.Pressure? pressure, Fast.SpecificEnergy? enthalpy, Fast.Ratio? RepeatTolerance = null)
        {
            if (pressure is null || enthalpy is null)
                return;

            ((Fluid)this).UpdatePH(pressure.Value, enthalpy.Value, RepeatTolerance);
        }

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Pressure and the Quality. A null input skips the update.</summary>
        public void UpdatePX(Fast.Pressure? pressure, double quality, double? RepeatTolerance = null)
        {
            if (pressure is null)
                return;

            ((Fluid)this).UpdatePX(pressure.Value, quality, RepeatTolerance);
        }

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Enthalpy and the Entropy. A null input skips the update.</summary>
        public void UpdateHS(Fast.SpecificEnergy? enthalpy, Fast.SpecificEntropy? entropy)
        {
            if (enthalpy is null || entropy is null)
                return;

            ((Fluid)this).UpdateHS(enthalpy.Value, entropy.Value);
        }

        /// <summary>Update the condition of the <see cref="Fluid"/> when you know the Temperature and the Entropy. A null input skips the update.</summary>
        public void UpdateTS(Fast.Temperature? temperature, Fast.SpecificEntropy? entropy)
        {
            if (temperature is null || entropy is null)
                return;

            ((Fluid)this).UpdateTS(temperature.Value, entropy.Value);
        }

        /// <summary>This is a Beta mehtod used only when looking a CustomFluids! A null input skips the update.</summary>
        public void UpdateCustomFluid(Fast.Pressure? pressure, Fast.Temperature? temperature)
        {
            if (pressure is null || temperature is null)
                return;

            ((Fluid)this).UpdateCustomFluid(pressure.Value, temperature.Value);
        }
    }
}
#endif

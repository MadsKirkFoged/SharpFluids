#if NET10_0_OR_GREATER
using EngineeringFluids.Fluids;
using EngineeringUnits;
using EngineeringUnits.Units;
using Newtonsoft.Json;
using Serilog;
using System;

namespace SharpFluids
{
    // The fluids EngineeringFluids has (managed equations of state built on EngineeringUnits.Fast) are calculated by it instead of CoolProp:
    // Ammonia, Water, CO2, R134a, Propane, n-Butane, Isobutane and the brines MPG, MEG and MPG2. CoolProp does everything else, and is the
    // fallback when EngineeringFluids cannot do an update.
    // All the Update overloads use it (EngineeringUnits and EngineeringUnits.Fast), and so do the properties computed on demand (Tsat,
    // GasDensity, LiquidDensity, GetSatTemperature, GetSatPressure) and the constants of the fluid (limits, critical point, freezing point).
    // The result is copied into the same properties CoolProp would fill, so everything else in Fluid works as before, and a Fluid that
    // EngineeringFluids can do everything for never creates a CoolProp state.
    // EngineeringFluids only exists for net10.0: the other targets use CoolProp for everything (the stubs at the bottom of this file).
    // FluidEngineStatistics counts what each engine did.
    public partial class Fluid
    {
        /// <summary>
        /// Use EngineeringFluids instead of CoolProp, for the fluids it has.<br></br>
        /// If EngineeringFluids fails on a state, the update falls back to CoolProp. When CoolProp fails too that is an ordinary failed update
        /// (see <see cref="OnUpdateFailure"/>); when CoolProp can do it a warning is logged, since EngineeringFluids should have been able to.<br></br>
        /// Set this to <see langword="false"/> to always use CoolProp; <see cref="UseEngineeringFluidsFor(FluidList, bool)"/> does it for one fluid.
        /// </summary>
        public static bool UseEngineeringFluids { get; set; } = true;

        // CoolProp's names (upper case) of the fluids switched off one by one. Replaced as a whole, never changed, so reading needs no lock
        private static volatile string[] engineeringFluidsOff = Array.Empty<string>();
        private static readonly object engineeringFluidsOffLock = new();

        /// <summary>
        /// Use (default) or do not use EngineeringFluids for one fluid, fx <c>Fluid.UseEngineeringFluidsFor(FluidList.Water, false)</c>
        /// </summary>
        public static void UseEngineeringFluidsFor(FluidList fluid, bool use) => UseEngineeringFluidsFor(FluidListToMediaType(fluid), use);

        /// <summary>
        /// Use (default) or do not use EngineeringFluids for one fluid
        /// </summary>
        public static void UseEngineeringFluidsFor(MediaType media, bool use)
        {
            if (media?.InternalName is null)
                return;

            string name = media.InternalName.ToUpperInvariant();

            lock (engineeringFluidsOffLock)
            {
                var off = new System.Collections.Generic.List<string>(engineeringFluidsOff);
                off.Remove(name);
                if (!use)
                    off.Add(name);
                engineeringFluidsOff = off.ToArray();
            }
        }

        /// <summary>
        /// Use EngineeringFluids instead of CoolProp for Ammonia (R717). The same as <see cref="UseEngineeringFluidsFor(FluidList, bool)"/> with <see cref="FluidList.Ammonia"/>
        /// </summary>
        public static bool UseEngineeringFluidsForAmmonia
        {
            get => Array.IndexOf(engineeringFluidsOff, "AMMONIA") < 0;
            set => UseEngineeringFluidsFor(FluidList.Ammonia, value);
        }

        // The EngineeringFluids state of this Fluid, for the media and fraction below. Null when EngineeringFluids does not have that fluid
        [JsonIgnore]
        private IEngineeringFluid? engineeringFluid;
        private bool engineeringFluidResolved;
        private string? engineeringFluidBackend, engineeringFluidName, engineeringFluidStatisticsName;
        private double? engineeringFluidFraction;

        // Why EngineeringFluids could not do the update CoolProp is now asked for - reported only if CoolProp can
        private Exception? engineeringFluidsFailure;
        private string? engineeringFluidsFailureMethod;

        /// <summary>How many updates of this <see cref="Fluid"/> EngineeringFluids has done - lets the tests see which engine ran</summary>
        [JsonIgnore]
        internal int EngineeringFluidsUpdateCount { get; private set; }

        /// <summary>
        /// The EngineeringFluids fluid for <paramref name="media"/>, or null when it has none.
        /// Only CoolProp's own equations of state (HEOS) and incompressible brines: a REFPROP (or other) backend was chosen on purpose
        /// </summary>
        private static IEngineeringFluid? CreateEngineeringFluid(MediaType media)
        {
            try
            {
                if (media.BackendType == "HEOS" && media.Mix == MixType.None)
                    return EngineeringFluid.TryCreate(media.InternalName, out IEngineeringFluid? pure) && pure is not IncompressibleBrine ? pure : null;

                //SharpFluids has the fraction in percent, EngineeringFluids as kg per kg
                if (media.BackendType == "INCOMP" && media.Mix == MixType.Mass && media.MassFration is double percent)
                    return EngineeringFluid.TryCreateBrine(media.InternalName, percent / 100, out IEngineeringFluid? brine) ? brine : null;
            }
            catch (ArgumentException)
            {
                //A fraction outside the data EngineeringFluids has for the brine
            }

            return null;
        }

        // The EngineeringFluids state for the current Media - a new one when the media or the fraction has changed
        private IEngineeringFluid? EngineeringFluidForMedia()
        {
            MediaType? media = Media;
            if (media is null)
                return null;

            if (!engineeringFluidResolved ||
                media.MassFration != engineeringFluidFraction ||
                !string.Equals(media.InternalName, engineeringFluidName, StringComparison.Ordinal) ||
                !string.Equals(media.BackendType, engineeringFluidBackend, StringComparison.Ordinal))
            {
                engineeringFluid = CreateEngineeringFluid(media);
                engineeringFluidBackend = media.BackendType;
                engineeringFluidName = media.InternalName;
                engineeringFluidFraction = media.MassFration;
                engineeringFluidStatisticsName = FluidEngineStatistics.Name(media.BackendType, media.InternalName);
                engineeringFluidResolved = true;
            }

            return engineeringFluid;
        }

        private static bool EngineeringFluidsIsOn(MediaType media)
        {
            if (!UseEngineeringFluids)
                return false;

            string[] off = engineeringFluidsOff;
            if (off.Length == 0)
                return true;

            foreach (string name in off)
            {
                if (string.Equals(name, media.InternalName, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Runs <paramref name="update"/> on EngineeringFluids and copies the state into this <see cref="Fluid"/>.
        /// Returns <see langword="false"/> when EngineeringFluids should not or could not be used - the caller then does the CoolProp update.
        /// <paramref name="twoPhase"/>: the update asks for a quality, which a brine does not have
        /// </summary>
        private bool TryUpdateWithEngineeringFluids(Action<IEngineeringFluid> update, string methodName, bool twoPhase = false)
        {
            engineeringFluidsFailure = null;

            if (Media is null || !EngineeringFluidsIsOn(Media))
                return false;

            IEngineeringFluid? fluid = EngineeringFluidForMedia();
            if (fluid is null)
                return false;

            if (twoPhase && fluid is IncompressibleBrine)
                return false;

            try
            {
                update(fluid);
                UpdateValuesFromEngineeringFluids(fluid);
                EngineeringFluidsUpdateCount++;
                FluidEngineStatistics.EngineeringFluidsUpdate(engineeringFluidStatisticsName);
                return true;
            }
            catch (Exception e)
            {
                //A failed update can leave the state half way - start from a new one next time
                engineeringFluidResolved = false;
                engineeringFluid = null;
                FluidEngineStatistics.EngineeringFluidsFallback(engineeringFluidStatisticsName);

                //NotSupported: an update the fluid does not have at all (fx density and entropy for a brine) - nothing went wrong
                if (e is not NotSupportedException)
                {
                    engineeringFluidsFailure = e;
                    engineeringFluidsFailureMethod = methodName;
                }

                return false;
            }
        }

        // CoolProp did the update EngineeringFluids could not: that is worth a warning, EngineeringFluids should have the same range
        partial void CoolPropDidTheUpdate()
        {
            if (engineeringFluidsFailure is null)
                return;

            FluidEngineStatistics.EngineeringFluidsFallbackSolvedByCoolProp(engineeringFluidStatisticsName);
            Log.Warning($"SharpFluid -> {engineeringFluidsFailureMethod} -> EngineeringFluids could not return your request but CoolProp could: {engineeringFluidsFailure}");
            engineeringFluidsFailure = null;
        }

        // Neither engine could do the update: the usual failed update, reported once by ReportUpdateFailure
        partial void CoolPropFailedToo() => engineeringFluidsFailure = null;

        /// <summary>
        /// The EngineeringFluids version of <see cref="UpdateValues"/>: sets the same properties, from <paramref name="fluid"/>, and builds
        /// the values with the same factories as the CoolProp wrapper (AbstractState)
        /// </summary>
        private void UpdateValuesFromEngineeringFluids(IEngineeringFluid fluid)
        {
            if (!double.IsFinite(fluid.Temperature.SI) || !double.IsFinite(fluid.Density.SI) ||
                !double.IsFinite(fluid.Pressure.SI) || !double.IsFinite(fluid.Enthalpy.SI))
                throw new InvalidOperationException($"EngineeringFluids returned a state that is not finite: T={fluid.Temperature}, D={fluid.Density}, P={fluid.Pressure}, H={fluid.Enthalpy}");

            //Removed cache values
            tsat_Cache = null;
            CacheMode = false;

            Phase = (Phases)(int)fluid.Phase;

            if (fluid is IncompressibleBrine brine)
            {
                //As UpdateValues does for CoolProp's incompressible backend: no sound speed, molar mass, compressibility, quality or surface tension
                T_freeze = Temperature.FromKelvins(brine.T_freeze.SI);
            }
            else
            {
                //CoolProp reports 0 where EngineeringFluids says NaN (between the saturation lines)
                SoundSpeed = double.IsNaN(fluid.SoundSpeed.SI) ? Speed.Zero : Speed.FromMeterPerSecond(fluid.SoundSpeed.SI);
                MolarMass = MolarMass.FromKilogramPerMole(fluid.MolarMass.SI);
                Compressibility = fluid.Compressibility;

                Quality = fluid.Quality;

                if (Phase is Phases.Twophase)
                {
                    SurfaceTension = ForcePerLength.FromNewtonPerMeter(fluid.SurfaceTension.SI);

                    //In two-phase the saturation temperature is the temperature - no need to ask CoolProp later
                    tsat_Cache = Temperature.FromKelvins(fluid.Temperature.SI);
                }
                else
                {
                    //Only two-phase has a surface tension - outside it the value of an earlier two-phase update must not stay
                    SurfaceTension = null;
                }

                //Not set here (the CoolProp wrapper returns 0 for all of them anyway): Tau, Delta, fugacity_coefficient, fugacity, gibbsmolar,
                //gibbsmolar_excess, Alpha0, AlphaR, AlphaR_dDelta, AlphaR_dTau, Alpha0_dTau. Nor the cache_* fields, which nothing reads
                if (ReadExtendedProperties)
                {
                    umolar = fluid.MolarInternalEnergy.SI;
                    rhomolar = fluid.Rhomolar.SI;
                }
            }

            Enthalpy = SpecificEnergy.FromJoulePerKilogram(fluid.Enthalpy.SI);
            Temperature = Temperature.FromKelvins(fluid.Temperature.SI);
            Pressure = Pressure.From(fluid.Pressure.SI, PressureUnit.Pascal);

            Entropy = SpecificEntropy.FromJoulePerKilogramKelvin(fluid.Entropy.SI);
            Density = Density.FromKilogramPerCubicMeter(fluid.Density.SI);
            Cp = SpecificEntropy.FromJoulePerKilogramKelvin(fluid.Cp.SI);
            Cv = SpecificEntropy.FromJoulePerKilogramKelvin(fluid.Cv.SI);
            //A fluid without a transport model (ethylene) gives NaN, where the CoolProp wrapper gives 0
            DynamicViscosity = DynamicViscosity.FromPascalSecond(ZeroIfNaN(fluid.DynamicViscosity.SI));
            Prandtl = ZeroIfNaN(fluid.Prandtl);

            InternalEnergy = SpecificEnergy.FromJoulePerKilogram(fluid.InternalEnergy.SI);
            Conductivity = ThermalConductivity.FromWattPerMeterKelvin(ZeroIfNaN(fluid.Conductivity.SI));
            FailState = false;
        }

        private static double ZeroIfNaN(double value) => double.IsNaN(value) ? 0 : value;

        // The update CoolProp's REF.update(pair, value1, value2) would do (same pairs, same order, SI values), on EngineeringFluids.
        // The updates that can land in two-phase use the Exact variants, which solve the saturation state against the equation of state
        private static void Update(IEngineeringFluid fluid, input_pairs pair, double value1, double value2)
        {
            switch (pair)
            {
                case input_pairs.PT_INPUTS:
                    fluid.UpdatePT(EngineeringUnits.Fast.Pressure.FromSI(value1), EngineeringUnits.Fast.Temperature.FromSI(value2));
                    break;
                case input_pairs.HmassP_INPUTS:
                    fluid.UpdatePHExact(EngineeringUnits.Fast.Pressure.FromSI(value2), (EngineeringUnits.Fast.Enthalpy)EngineeringUnits.Fast.SpecificEnergy.FromSI(value1));
                    break;
                case input_pairs.PSmass_INPUTS:
                    fluid.UpdatePSExact(EngineeringUnits.Fast.Pressure.FromSI(value1), EngineeringUnits.Fast.SpecificEntropy.FromSI(value2));
                    break;
                case input_pairs.PQ_INPUTS:
                    fluid.UpdatePXExact(EngineeringUnits.Fast.Pressure.FromSI(value1), value2);
                    break;
                case input_pairs.QT_INPUTS:
                    fluid.UpdateXTExact(value1, EngineeringUnits.Fast.Temperature.FromSI(value2));
                    break;
                case input_pairs.DmassT_INPUTS:
                    fluid.UpdateDT(EngineeringUnits.Fast.Density.FromSI(value1), EngineeringUnits.Fast.Temperature.FromSI(value2));
                    break;
                case input_pairs.DmassP_INPUTS:
                    fluid.UpdateDP(EngineeringUnits.Fast.Density.FromSI(value1), EngineeringUnits.Fast.Pressure.FromSI(value2));
                    break;
                case input_pairs.DmassHmass_INPUTS:
                    fluid.UpdateDH(EngineeringUnits.Fast.Density.FromSI(value1), (EngineeringUnits.Fast.Enthalpy)EngineeringUnits.Fast.SpecificEnergy.FromSI(value2));
                    break;
                case input_pairs.DmassSmass_INPUTS:
                    fluid.UpdateDS(EngineeringUnits.Fast.Density.FromSI(value1), EngineeringUnits.Fast.SpecificEntropy.FromSI(value2));
                    break;
                case input_pairs.HmassSmass_INPUTS:
                    fluid.UpdateHS((EngineeringUnits.Fast.Enthalpy)EngineeringUnits.Fast.SpecificEnergy.FromSI(value1), EngineeringUnits.Fast.SpecificEntropy.FromSI(value2));
                    break;
                case input_pairs.SmassT_INPUTS:
                    fluid.UpdateTS(EngineeringUnits.Fast.Temperature.FromSI(value2), EngineeringUnits.Fast.SpecificEntropy.FromSI(value1));
                    break;
                default:
                    throw new NotSupportedException($"EngineeringFluids has no update for {pair}");
            }
        }

        /// <summary>
        /// The update CoolProp's <c>REF.update(pair, value1, value2)</c> + <see cref="UpdateValues"/> would do, on EngineeringFluids.
        /// Returns <see langword="false"/> when EngineeringFluids should not or could not be used - the caller then does the CoolProp update.
        /// </summary>
        private bool TryUpdateWithEngineeringFluids(input_pairs pair, double value1, double value2, string methodName) =>
            TryUpdateWithEngineeringFluids(fluid => Update(fluid, pair, value1, value2), methodName,
                twoPhase: pair is input_pairs.PQ_INPUTS or input_pairs.QT_INPUTS);

        /// <summary>
        /// A saturation state (<see cref="input_pairs.PQ_INPUTS"/> or <see cref="input_pairs.QT_INPUTS"/>) from EngineeringFluids, without
        /// changing this <see cref="Fluid"/> - for Tsat, GasDensity, GetSatTemperature, ... Returns <see langword="false"/> when the caller has to ask CoolProp.
        /// </summary>
        private bool TrySaturationWithEngineeringFluids(input_pairs pair, double value1, double value2, out double kelvin, out double pascal, out double kilogramPerCubicMeter)
        {
            kelvin = pascal = kilogramPerCubicMeter = double.NaN;

            if (Media is null || !EngineeringFluidsIsOn(Media))
                return false;

            //The state of this Fluid is in its properties, not in the EngineeringFluids object, so that can be used for the lookup
            IEngineeringFluid? fluid = EngineeringFluidForMedia();
            if (fluid is null or IncompressibleBrine)
                return false;

            try
            {
                Update(fluid, pair, value1, value2);

                kelvin = fluid.Temperature.SI;
                pascal = fluid.Pressure.SI;
                kilogramPerCubicMeter = fluid.Density.SI;
                if (!double.IsFinite(kelvin) || !double.IsFinite(pascal) || !double.IsFinite(kilogramPerCubicMeter))
                    throw new InvalidOperationException($"EngineeringFluids returned a saturation state that is not finite: T={kelvin}, P={pascal}, D={kilogramPerCubicMeter}");

                FluidEngineStatistics.EngineeringFluidsUpdate(engineeringFluidStatisticsName);
                return true;
            }
            catch (Exception e)
            {
                engineeringFluidResolved = false;
                engineeringFluid = null;
                FluidEngineStatistics.EngineeringFluidsFallback(engineeringFluidStatisticsName);
                Log.Debug($"SharpFluid -> EngineeringFluids could not return the saturation state for {pair} {value1} and {value2}, falling back to CoolProp: {e.Message}");
                return false;
            }
        }

        // Tmin, Tmax and the fraction limits of a brine do not depend on its fraction, so they are read from any state of it.
        // 30 % is inside the data of all the brines EngineeringFluids has
        private const double BrineProbeFraction = 0.3;
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IncompressibleBrine?> BrineProbes = new(StringComparer.Ordinal);

        private IncompressibleBrine? BrineOfMedia()
        {
            MediaType? media = Media;
            if (media is null || media.BackendType != "INCOMP" || media.Mix != MixType.Mass || media.InternalName is null || !EngineeringFluidsIsOn(media))
                return null;

            if (media.MassFration is not null && EngineeringFluidForMedia() is IncompressibleBrine brine)
                return brine;

            return BrineProbes.GetOrAdd(media.InternalName, static name =>
                EngineeringFluid.TryCreateBrine(name, BrineProbeFraction, out IEngineeringFluid? probe) ? probe as IncompressibleBrine : null);
        }

        /// <summary>
        /// The constants <see cref="UpdateFluidConstants"/> reads from CoolProp, from EngineeringFluids. <see langword="false"/> when it does not have the fluid
        /// </summary>
        private bool TryFluidConstantsFromEngineeringFluids(FluidConstantValues constants)
        {
            if (Media is null || !EngineeringFluidsIsOn(Media))
                return false;

            try
            {
                //Rounded towards the inside exactly as the CoolProp wrapper (AbstractState) does, so the limits can be handed back to either engine
                if (BrineOfMedia() is IncompressibleBrine brine)
                {
                    constants.Tmax = Temperature.FromKelvins(AbstractState.KeptBelow(brine.LimitTemperatureMax.SI));
                    constants.Tmin = Temperature.FromKelvins(AbstractState.KeptAbove(brine.LimitTemperatureMin.SI));
                    constants.FractionMin = brine.MassFractionMin;
                    constants.FractionMax = brine.MassFractionMax;
                    constants.IsHelmholtz = false;
                    return true;
                }

                IEngineeringFluid? fluid = EngineeringFluidForMedia();
                if (fluid is null or IncompressibleBrine)
                    return false;

                constants.Tmax = Temperature.FromKelvins(AbstractState.KeptBelow(fluid.LimitTemperatureMax.SI));
                constants.Tmin = Temperature.FromKelvins(AbstractState.KeptAbove(fluid.LimitTemperatureMin.SI));
                constants.TCritical = Temperature.FromKelvins(AbstractState.KeptBelow(fluid.CriticalTemperature.SI));
                constants.PCritical = Pressure.From(AbstractState.KeptBelow(fluid.CriticalPressure.SI), PressureUnit.Pascal);
                constants.PTriple = Pressure.From(AbstractState.KeptAbove(fluid.LimitPressureMin.SI), PressureUnit.Pascal);
                constants.PMax = Pressure.From(AbstractState.KeptBelow(fluid.LimitPressureMax.SI), PressureUnit.Pascal);
                constants.IsHelmholtz = true;
                return true;
            }
            catch (Exception e)
            {
                Log.Debug($"SharpFluid -> EngineeringFluids could not return the constants of {Media.InternalName}, asking CoolProp: {e.Message}");
                return false;
            }
        }

        /// <summary>The lowest and highest fraction (kg per kg) of a brine, from EngineeringFluids. <see langword="false"/> when it does not have the brine</summary>
        private bool TryFractionLimitsFromEngineeringFluids(out double min, out double max)
        {
            min = max = double.NaN;

            if (BrineOfMedia() is not IncompressibleBrine brine)
                return false;

            min = brine.MassFractionMin;
            max = brine.MassFractionMax;
            return true;
        }

        /// <summary>The freezing temperature of the brine at the fraction of <see cref="Media"/>, from EngineeringFluids. <see langword="false"/> when it does not have the brine</summary>
        private bool TryFreezeTemperatureFromEngineeringFluids(out double kelvin)
        {
            kelvin = double.NaN;

            if (Media?.MassFration is null || BrineOfMedia() is not IncompressibleBrine brine)
                return false;

            kelvin = brine.T_freeze.SI;
            return double.IsFinite(kelvin);
        }
    }
}
#else
namespace SharpFluids
{
    // EngineeringFluids is net10.0 only: here CoolProp does everything
    public partial class Fluid
    {
        private bool TryUpdateWithEngineeringFluids(input_pairs pair, double value1, double value2, string methodName) => false;

        private bool TrySaturationWithEngineeringFluids(input_pairs pair, double value1, double value2, out double kelvin, out double pascal, out double kilogramPerCubicMeter)
        {
            kelvin = pascal = kilogramPerCubicMeter = double.NaN;
            return false;
        }

        private bool TryFluidConstantsFromEngineeringFluids(FluidConstantValues constants) => false;

        private bool TryFractionLimitsFromEngineeringFluids(out double min, out double max)
        {
            min = max = double.NaN;
            return false;
        }

        private bool TryFreezeTemperatureFromEngineeringFluids(out double kelvin)
        {
            kelvin = double.NaN;
            return false;
        }
    }
}
#endif

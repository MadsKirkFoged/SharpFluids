#if NET10_0_OR_GREATER
using EngineeringUnits;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using SharpFluids;
using System;
using Fast = EngineeringUnits.Fast;

namespace UnitsTests;

/// <summary>
/// FastFluid: the Fluid with EngineeringUnits.Fast properties - null exactly where the EngineeringUnits ones are null.
/// </summary>
[TestClass]
public class FastFluidTests
{
    private static readonly Fast.Pressure P3bar = Fast.Pressure.FromBar(3);
    private static readonly Fast.Temperature T237C = Fast.Temperature.FromDegreeCelsius(237);

    // Superheated water at 3 bar and 237 °C (the state used in WaterTests.UpdatePT)
    private static FastFluid SuperheatedWater()
    {
        var water = new FastFluid(FluidList.Water);
        water.UpdatePT(P3bar, T237C);
        Assert.IsFalse(water.FailState);
        return water;
    }

    private static Fluid SuperheatedWaterClassic()
    {
        var water = new Fluid(FluidList.Water);
        Engines.WithCoolProp(() => water.UpdatePT(Pressure.FromBar(3), Temperature.FromDegreeCelsius(237)));
        Assert.IsFalse(water.FailState);
        return water;
    }

    private static void AssertClose(double expected, double actual) =>
        Assert.AreEqual(expected, actual, Math.Abs(expected) * 1e-12);

    [TestMethod]
    public void NewFluidHasNoStateButHasLimits()
    {
        var water = new FastFluid(FluidList.Water);

        Assert.IsNull(water.Pressure);
        Assert.IsNull(water.Temperature);
        Assert.IsNull(water.Enthalpy);
        Assert.IsNull(water.Entropy);
        Assert.IsNull(water.Density);
        Assert.IsNull(water.MassFlow);
        Assert.IsNull(water.Mass);
        Assert.IsNull(water.Tsat);
        Assert.IsNull(water.VolumeFlow);

        Assert.IsNotNull(water.CriticalPressure);
        Assert.IsNotNull(water.CriticalTemperature);
        Assert.IsNotNull(water.LimitTemperatureMax);
        Assert.IsNotNull(water.LimitTemperatureMin);
        Assert.IsNotNull(water.LimitPressureMin);
        Assert.IsNotNull(water.LimitPressureMax);
    }

    [TestMethod]
    public void UpdateGivesTheSameStateAsFluid()
    {
        Fluid expected = SuperheatedWaterClassic();
        FastFluid water = SuperheatedWater();

        Assert.AreEqual(expected.Phase, water.Phase);
        Assert.AreEqual(expected.Quality, water.Quality, 1e-12);
        AssertClose(expected.Pressure.SI, water.Pressure.SI);
        AssertClose(expected.Temperature.SI, water.Temperature.SI);
        AssertClose(expected.Enthalpy.SI, water.Enthalpy.SI);
        AssertClose(expected.Entropy.SI, water.Entropy.SI);
        AssertClose(expected.Density.SI, water.Density.SI);
        AssertClose(expected.Cp.SI, water.Cp.SI);
        AssertClose(expected.Cv.SI, water.Cv.SI);
        AssertClose(expected.DynamicViscosity.SI, water.DynamicViscosity.SI);
        AssertClose(expected.Conductivity.SI, water.Conductivity.SI);
        AssertClose(expected.SoundSpeed.SI, water.SoundSpeed.SI);
        AssertClose(expected.MolarMass.SI, water.MolarMass.SI);
        AssertClose(expected.InternalEnergy.SI, water.InternalEnergy.SI);
        AssertClose(expected.Tsat.SI, water.Tsat.SI);
        AssertClose(expected.CriticalPressure.SI, water.CriticalPressure.SI);

        Assert.IsNull(water.SurfaceTension, "single phase has no surface tension");
    }

    [TestMethod]
    public void SettingAPropertyWritesThroughToTheFluid()
    {
        var water = new FastFluid(FluidList.Water);
        Fluid asFluid = water;

        water.Pressure = Fast.Pressure.FromBar(5);
        Assert.IsNotNull(water.Pressure);
        Assert.AreEqual(5, water.Pressure.Value.Bar, 1e-12);
        Assert.IsNotNull(asFluid.Pressure);
        AssertClose(water.Pressure.Value.SI, asFluid.Pressure.SI);

        water.Pressure = null;
        Assert.IsNull(water.Pressure);
        Assert.IsNull(asFluid.Pressure);
    }

    [TestMethod]
    public void MassFlowAndMassStayExclusive()
    {
        var water = new FastFluid(FluidList.Water);

        water.MassFlow = Fast.MassFlow.FromKilogramPerSecond(2);
        Assert.IsNotNull(water.MassFlow);
        Assert.AreEqual(2, water.MassFlow.Value.KilogramPerSecond, 1e-12);

        Assert.ThrowsException<InvalidOperationException>(() => water.Mass = Fast.Mass.FromKilogram(1));
    }

    [TestMethod]
    public void NullInputSkipsTheUpdateLikeFluidDoes()
    {
        var mode = Fluid.OnUpdateFailure;
        Fluid.OnUpdateFailure = UpdateFailureMode.Throw;
        try
        {
            var water = SuperheatedWater();
            var enthalpy = water.Enthalpy;
            Fast.Pressure? noPressure = null;
            Fast.Temperature? noTemperature = null;

            //None of these may reach CoolProp (it would throw in Throw mode)
            water.UpdatePT(noPressure, Fast.Temperature.FromDegreeCelsius(20));
            water.UpdatePH(P3bar, null);
            water.UpdatePS(null, null);
            water.UpdatePX(noPressure, 0.5);
            water.UpdateXT(0.5, noTemperature);
            water.UpdateDT(null, T237C);
            water.UpdateHS(null, null);

            Assert.IsFalse(water.FailState);
            Assert.AreEqual(enthalpy, water.Enthalpy);
            Assert.AreEqual(237, water.Temperature.Value.DegreeCelsius, 1e-9);
        }
        finally
        {
            Fluid.OnUpdateFailure = mode;
        }
    }

    [TestMethod]
    public void NullableInputsDoTheUpdate()
    {
        Fluid expected = SuperheatedWaterClassic();
        var water = new FastFluid(FluidList.Water);
        Fast.Pressure? p = P3bar;
        Fast.Temperature? t = T237C;

        water.UpdatePT(p, t);

        Assert.IsFalse(water.FailState);
        AssertClose(expected.Enthalpy.SI, water.Enthalpy.SI);
    }

    [TestMethod]
    public void JsonIsTheFluidJson()
    {
        // The same update on both, so the same engine calculated them and the values are equal to the last digit
        var expected = new Fluid(FluidList.Water);
        expected.UpdatePT(P3bar, T237C);
        FastFluid water = SuperheatedWater();

        Assert.IsTrue(JToken.DeepEquals(JObject.Parse(expected.SaveAsJSON()), JObject.Parse(water.SaveAsJSON())), "FastFluid must serialize exactly as Fluid");

        var loaded = Newtonsoft.Json.JsonConvert.DeserializeObject<FastFluid>(water.SaveAsJSON());
        Assert.IsNotNull(loaded);
        AssertClose(water.Pressure.SI, loaded.Pressure.SI);
        AssertClose(water.Temperature.SI, loaded.Temperature.SI);
        AssertClose(water.Enthalpy.SI, loaded.Enthalpy.SI);
        AssertClose(water.Density.SI, loaded.Density.SI);
        Assert.IsNull(loaded.SurfaceTension);
        Assert.IsNull(loaded.MassFlow);
    }

    [TestMethod]
    public void SaturationLookups()
    {
        var water = SuperheatedWater();

        Assert.IsNotNull(water.Tsat);
        Assert.AreEqual(133.5, water.Tsat.Value.DegreeCelsius, 0.1);

        AssertClose(water.Tsat.SI, water.GetSatTemperature(P3bar).SI);
        Assert.AreEqual(3, water.GetSatPressure(water.Tsat).Bar, 1e-6);

        Fast.Pressure? noPressure = null;
        Fast.Temperature? noTemperature = null;
        Assert.IsNull(water.GetSatTemperature(noPressure));
        Assert.IsNull(water.GetSatPressure(noTemperature));
    }

    [TestMethod]
    public void SurfaceTensionIsOnlyThereInTwoPhase()
    {
        var water = new FastFluid(FluidList.Water);

        water.UpdatePX(P3bar, 0.5);
        Assert.AreEqual(Phases.Twophase, water.Phase);
        Assert.IsNotNull(water.SurfaceTension);
        Assert.IsNotNull(water.GasDensity);
        Assert.IsNotNull(water.LiquidDensity);
        Assert.IsTrue(water.GasDensity < water.Density && water.Density < water.LiquidDensity);

        //Used to keep the value of the two-phase update before
        water.UpdatePT(P3bar, T237C);
        Assert.IsNull(water.SurfaceTension);
    }

    [TestMethod]
    public void SurfaceTensionIsClearedInFluidToo()
    {
        var water = new Fluid(FluidList.Water);

        water.UpdatePX(Pressure.FromBar(3), 0.5);
        Assert.IsNotNull(water.SurfaceTension);

        water.UpdatePT(Pressure.FromBar(3), Temperature.FromDegreeCelsius(237));
        Assert.IsNull(water.SurfaceTension);
    }

    [TestMethod]
    public void VolumeFlowFollowsMassFlow()
    {
        var water = SuperheatedWater();
        Assert.IsNull(water.VolumeFlow);

        water.MassFlow = Fast.MassFlow.FromKilogramPerSecond(2);

        Fast.VolumeFlow expected = water.MassFlow.Value / water.Density.Value;
        Assert.IsNotNull(water.VolumeFlow);
        AssertClose(expected.SI, water.VolumeFlow.SI);
    }

    [TestMethod]
    public void NullCarriesThroughArithmetic()
    {
        var water = SuperheatedWater();

        //MassFlow was never set, so anything built on it is null - like in EngineeringUnits
        Fast.Power? q = water.MassFlow * (water.Enthalpy - Fast.SpecificEnergy.FromKilojoulePerKilogram(100));
        Assert.IsNull(q);

        water.MassFlow = Fast.MassFlow.FromKilogramPerSecond(2);
        q = water.MassFlow * (water.Enthalpy - Fast.SpecificEnergy.FromKilojoulePerKilogram(100));
        Assert.IsNotNull(q);
    }

    [TestMethod]
    public void AmmoniaStillGoesThroughEngineeringFluids()
    {
        var ammonia = new FastFluid(FluidList.Ammonia);
        ammonia.UpdatePT(Fast.Pressure.FromBar(5), Fast.Temperature.FromDegreeCelsius(40));

        Assert.IsFalse(ammonia.FailState);
        Assert.AreEqual(1, ammonia.EngineeringFluidsUpdateCount);
        Assert.IsNotNull(ammonia.Density);
    }
}
#endif

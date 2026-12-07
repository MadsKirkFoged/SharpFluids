#if NET10_0_OR_GREATER
using EngineeringUnits;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SharpFluids;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Fast = EngineeringUnits.Fast;

namespace UnitsTests;

/// <summary>
/// SharpFluids calculates every fluid EngineeringFluids has with it instead of CoolProp, not only Ammonia (AmmoniaEngineeringFluidsTests):
/// the updates, the saturation properties and the constants. It must give what CoolProp gives from the same inputs, and must not reach CoolProp.
/// </summary>
[TestClass]
public class EngineeringFluidsRoutingTests
{
    private const double RelTol = 1e-7;

    private static Pressure Bar(double bar) => Pressure.FromBar(bar);
    private static Temperature C(double celsius) => Temperature.FromDegreeCelsius(celsius);

    private sealed record Case(string Name, string StatisticsName, Func<Fluid> Create, (string Name, Action<Fluid> Set)[] States);

    private static Fluid Brine(FluidList type, double percent)
    {
        var fluid = new Fluid(type);
        fluid.SetFraction(percent);
        return fluid;
    }

    private static Case[] IfEngineeringFluidsHas(string name, Case c) =>
        EngineeringFluids.Fluids.EngineeringFluid.IsSupported(name) ? [c] : [];

    private static readonly Case[] Cases =
    [
        new("Ammonia", "HEOS::AMMONIA", () => new Fluid(FluidList.Ammonia),
        [
            ("gas 5 bar 40 °C", f => f.UpdatePT(Bar(5), C(40))),
            ("liquid 20 bar 0 °C", f => f.UpdatePT(Bar(20), C(0))),
            ("two-phase 5 bar q=0.3", f => f.UpdatePX(Bar(5), 0.3)),
        ]),
        new("Water", "HEOS::WATER", () => new Fluid(FluidList.Water),
        [
            ("liquid 3 bar 15 °C", f => f.UpdatePT(Bar(3), C(15))),
            ("liquid 2 bar 80 °C", f => f.UpdatePT(Bar(2), C(80))),
            ("steam 1 bar 150 °C", f => f.UpdatePT(Bar(1), C(150))),
            ("two-phase 1 bar q=0.4", f => f.UpdatePX(Bar(1), 0.4)),
        ]),
        new("CO2", "HEOS::CARBONDIOXIDE", () => new Fluid(FluidList.CO2),
        [
            ("gas 20 bar 20 °C", f => f.UpdatePT(Bar(20), C(20))),
            ("liquid 60 bar 10 °C", f => f.UpdatePT(Bar(60), C(10))),
            ("supercritical 100 bar 60 °C", f => f.UpdatePT(Bar(100), C(60))),
            ("two-phase 30 bar q=0.5", f => f.UpdatePX(Bar(30), 0.5)),
        ]),
        new("R134a", "HEOS::R134A", () => new Fluid(FluidList.R134a),
        [
            ("gas 2 bar 30 °C", f => f.UpdatePT(Bar(2), C(30))),
            ("liquid 15 bar 20 °C", f => f.UpdatePT(Bar(15), C(20))),
            ("two-phase 5 bar q=0.3", f => f.UpdatePX(Bar(5), 0.3)),
        ]),
        new("Propane", "HEOS::N-PROPANE", () => new Fluid(FluidList.nPropane),
        [
            ("gas 1 bar 40 °C", f => f.UpdatePT(Bar(1), C(40))),
            ("liquid 20 bar 10 °C", f => f.UpdatePT(Bar(20), C(10))),
            ("two-phase 5 bar q=0.6", f => f.UpdatePX(Bar(5), 0.6)),
        ]),
        new("n-Butane", "HEOS::N-BUTANE", () => new Fluid(FluidList.R600),
        [
            ("gas 1 bar 40 °C", f => f.UpdatePT(Bar(1), C(40))),
            ("liquid 20 bar 10 °C", f => f.UpdatePT(Bar(20), C(10))),
            ("two-phase 2 bar q=0.6", f => f.UpdatePX(Bar(2), 0.6)),
        ]),
        new("Isobutane", "HEOS::ISOBUTANE", () => new Fluid(FluidList.R600a),
        [
            ("gas 1 bar 40 °C", f => f.UpdatePT(Bar(1), C(40))),
            ("liquid 20 bar 10 °C", f => f.UpdatePT(Bar(20), C(10))),
            ("two-phase 2 bar q=0.6", f => f.UpdatePX(Bar(2), 0.6)),
        ]),
        // Fluids newer EngineeringFluids versions have: checked once the referenced version has them
        .. IfEngineeringFluidsHas("ETHANE", new("Ethane", "HEOS::ETHANE", () => new Fluid(FluidList.Ethane),
        [
            ("gas 5 bar 20 °C", f => f.UpdatePT(Bar(5), C(20))),
            ("liquid 30 bar -40 °C", f => f.UpdatePT(Bar(30), C(-40))),
            ("two-phase 10 bar q=0.4", f => f.UpdatePX(Bar(10), 0.4)),
        ])),
        .. IfEngineeringFluidsHas("N-PENTANE", new("n-Pentane", "HEOS::N-PENTANE", () => new Fluid(FluidList.nPentane),
        [
            ("gas 1 bar 80 °C", f => f.UpdatePT(Bar(1), C(80))),
            ("liquid 5 bar 20 °C", f => f.UpdatePT(Bar(5), C(20))),
            ("two-phase 1 bar q=0.5", f => f.UpdatePX(Bar(1), 0.5)),
        ])),
        // No transport model in CoolProp: viscosity, conductivity and Prandtl are 0 from both engines
        .. IfEngineeringFluidsHas("ETHYLENE", new("Ethylene", "HEOS::ETHYLENE", () => new Fluid(FluidList.Ethylene),
        [
            ("gas 5 bar 20 °C", f => f.UpdatePT(Bar(5), C(20))),
            ("liquid 30 bar -40 °C", f => f.UpdatePT(Bar(30), C(-40))),
            ("two-phase 10 bar q=0.4", f => f.UpdatePX(Bar(10), 0.4)),
        ])),
        new("MPG 30 %", "INCOMP::MPG", () => Brine(FluidList.MixPropyleneGlycolAQ, 30),
        [
            ("2 bar -5 °C", f => f.UpdatePT(Bar(2), C(-5))),
            ("2 bar 30 °C", f => f.UpdatePT(Bar(2), C(30))),
        ]),
        new("MEG 30 %", "INCOMP::MEG", () => Brine(FluidList.MixEthyleneGlycolAQ, 30),
        [
            ("2 bar -5 °C", f => f.UpdatePT(Bar(2), C(-5))),
            ("2 bar 30 °C", f => f.UpdatePT(Bar(2), C(30))),
        ]),
        new("MPG2 30 %", "INCOMP::MPG2", () => Brine(FluidList.MixMelinderPropyleneGlycol, 30),
        [
            ("2 bar -5 °C", f => f.UpdatePT(Bar(2), C(-5))),
            ("2 bar 30 °C", f => f.UpdatePT(Bar(2), C(30))),
        ]),
    ];

    private static Fast.Pressure P(Fluid f) => Fast.Pressure.FromSI(f.Pressure.SI);
    private static Fast.Temperature T(Fluid f) => Fast.Temperature.FromSI(f.Temperature.SI);
    private static Fast.SpecificEnergy H(Fluid f) => Fast.SpecificEnergy.FromSI(f.Enthalpy.SI);
    private static Fast.SpecificEntropy S(Fluid f) => Fast.SpecificEntropy.FromSI(f.Entropy.SI);
    private static Fast.Density D(Fluid f) => Fast.Density.FromSI(f.Density.SI);

    private static bool IsBrine(Fluid f) => f.Media.BackendType == "INCOMP";

    // Each update with the EngineeringUnits overload and with the EngineeringUnits.Fast one. The inputs come from the reference state r
    private static readonly (string Name, Func<Fluid, bool> AppliesTo, Action<Fluid, Fluid> Classic, Action<Fluid, Fluid> Fast)[] Updates =
    [
        ("PT", r => r.Phase is not Phases.Twophase, (f, r) => f.UpdatePT(r.Pressure, r.Temperature), (f, r) => f.UpdatePT(P(r), T(r))),
        ("PH", _ => true, (f, r) => f.UpdatePH(r.Pressure, r.Enthalpy), (f, r) => f.UpdatePH(P(r), H(r))),
        ("PS", _ => true, (f, r) => f.UpdatePS(r.Pressure, r.Entropy), (f, r) => f.UpdatePS(P(r), S(r))),
        ("PX", r => r.Phase is Phases.Twophase, (f, r) => f.UpdatePX(r.Pressure, r.Quality), (f, r) => f.UpdatePX(P(r), r.Quality)),
        ("XT", r => r.Phase is Phases.Twophase, (f, r) => f.UpdateXT(r.Quality, r.Temperature), (f, r) => f.UpdateXT(r.Quality, T(r))),
        ("DT", r => !IsBrine(r) && r.Phase is not Phases.Twophase, (f, r) => f.UpdateDT(r.Density, r.Temperature), (f, r) => f.UpdateDT(D(r), T(r))),
        // Not the brines: SharpFluids' CoolProp cannot do density-pressure for them, EngineeringFluids can
        ("DP", r => !IsBrine(r) && r.Phase is not Phases.Twophase, (f, r) => f.UpdateDP(r.Density, r.Pressure), (f, r) => f.UpdateDP(D(r), P(r))),
    ];

    // SurfaceTension is null outside two-phase: NaN here. Tsat, GasDensity and LiquidDensity are calculated when they are read
    private static readonly (string Name, bool BrineHasIt, Func<Fluid, double> Get)[] Properties =
    [
        ("T", true, f => f.Temperature?.SI ?? double.NaN),
        ("P", true, f => f.Pressure?.SI ?? double.NaN),
        ("D", true, f => f.Density?.SI ?? double.NaN),
        ("H", true, f => f.Enthalpy?.SI ?? double.NaN),
        ("S", true, f => f.Entropy?.SI ?? double.NaN),
        ("U", true, f => f.InternalEnergy?.SI ?? double.NaN),
        ("Cp", true, f => f.Cp?.SI ?? double.NaN),
        ("Cv", true, f => f.Cv?.SI ?? double.NaN),
        ("Mu", true, f => f.DynamicViscosity?.SI ?? double.NaN),
        ("K", true, f => f.Conductivity?.SI ?? double.NaN),
        ("Pr", true, f => f.Prandtl),
        ("Tfreeze", true, f => f.T_freeze?.SI ?? double.NaN),
        ("W", false, f => f.SoundSpeed?.SI ?? double.NaN),
        ("Z", false, f => f.Compressibility),
        ("M", false, f => f.MolarMass?.SI ?? double.NaN),
        ("Q", false, f => f.Quality),
        ("Sigma", false, f => f.SurfaceTension?.SI ?? double.NaN),
        ("Tsat", false, f => f.Tsat?.SI ?? double.NaN),
        ("GasD", false, f => f.GasDensity?.SI ?? double.NaN),
        ("LiqD", false, f => f.LiquidDensity?.SI ?? double.NaN),
    ];

    // Enthalpy and entropy pass through zero at the brines' reference state, so they also get an absolute tolerance
    private static bool Close(double expected, double actual) =>
        expected == actual || (double.IsNaN(expected) && double.IsNaN(actual)) || Math.Abs(expected - actual) <= RelTol * Math.Max(Math.Abs(expected), 1);

    private static string Number(double value) => value.ToString("G12", CultureInfo.InvariantCulture);

    [TestMethod]
    public void SameStateAsCoolProp()
    {
        var problems = new List<string>();

        foreach (Case c in Cases)
        {
            foreach (var (stateName, set) in c.States)
            {
                Fluid reference = Engines.WithCoolProp(() =>
                {
                    Fluid fluid = c.Create();
                    set(fluid);
                    return fluid;
                });
                Assert.IsFalse(reference.FailState, $"{c.Name} {stateName}");

                foreach (var update in Updates.Where(u => u.AppliesTo(reference)))
                {
                    // CoolProp, with everything that is calculated when it is read
                    (Fluid coolProp, double[] expected) = Engines.WithCoolProp(() =>
                    {
                        Fluid fluid = c.Create();
                        update.Classic(fluid, reference);
                        return (fluid, Properties.Select(p => p.Get(fluid)).ToArray());
                    });

                    foreach (var (overload, apply) in new[] { ("EngineeringUnits", update.Classic), ("Fast", update.Fast) })
                    {
                        FluidEngineCounts before = Counts(c.StatisticsName);
                        Fluid engineeringFluids = c.Create();
                        apply(engineeringFluids, reference);
                        double[] actual = Properties.Select(p => p.Get(engineeringFluids)).ToArray();
                        FluidEngineCounts after = Counts(c.StatisticsName);

                        string where = $"{c.Name}: {update.Name} ({overload}) at {stateName}";

                        if (engineeringFluids.EngineeringFluidsUpdateCount != 1)
                            problems.Add($"{where}: EngineeringFluids did not do the update");
                        if (after.CoolPropUpdates != before.CoolPropUpdates || after.CoolPropStatesCreated != before.CoolPropStatesCreated || engineeringFluids.CoolPropStateIfCreated is not null)
                            problems.Add($"{where}: reached CoolProp");

                        if (coolProp.FailState != engineeringFluids.FailState)
                            problems.Add($"{where}: FailState CoolProp={coolProp.FailState} EngineeringFluids={engineeringFluids.FailState}");
                        if (coolProp.Phase != engineeringFluids.Phase)
                            problems.Add($"{where}: Phase CoolProp={coolProp.Phase} EngineeringFluids={engineeringFluids.Phase}");

                        bool twoPhase = coolProp.Phase is Phases.Twophase;

                        for (int i = 0; i < Properties.Length; i++)
                        {
                            var (name, brineHasIt, _) = Properties[i];

                            if (IsBrine(reference) && !brineHasIt)
                                continue;

                            // CoolProp's SoundSpeed is 0 everywhere in two-phase
                            if (twoPhase && name == "W")
                                continue;

                            if (!Close(expected[i], actual[i]))
                                problems.Add($"{where}: {name} CoolProp={Number(expected[i])} EngineeringFluids={Number(actual[i])} (rel {Math.Abs(expected[i] - actual[i]) / Math.Abs(expected[i]):E1})");
                        }
                    }
                }
            }
        }

        Assert.AreEqual(0, problems.Count, Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void SameSaturationLineAsCoolProp()
    {
        var problems = new List<string>();

        foreach (Case c in Cases.Where(c => !c.StatisticsName.StartsWith("INCOMP")))
        {
            // From just above the triple point to just below the critical point
            Fluid limits = c.Create();
            double low = limits.LimitPressureMin.Pascal, high = limits.CriticalPressure.Pascal;

            foreach (double share in new[] { 0.001, 0.01, 0.1, 0.3, 0.6, 0.9, 0.99 })
            {
                Pressure pressure = Pressure.FromPascal(low + share * (high - low));

                (double tsat, double psat) = Engines.WithCoolProp(() =>
                {
                    Fluid fluid = c.Create();
                    Temperature t = fluid.GetSatTemperature(pressure);
                    return (t.SI, fluid.GetSatPressure(t).SI);
                });

                FluidEngineCounts before = Counts(c.StatisticsName);
                Fluid engineeringFluids = c.Create();
                Temperature temperature = engineeringFluids.GetSatTemperature(pressure);
                Pressure back = engineeringFluids.GetSatPressure(temperature);
                FluidEngineCounts after = Counts(c.StatisticsName);

                string where = $"{c.Name} at {pressure.Bar:G6} bar";
                if (after.CoolPropUpdates != before.CoolPropUpdates || after.CoolPropStatesCreated != before.CoolPropStatesCreated)
                    problems.Add($"{where}: reached CoolProp");
                if (!Close(tsat, temperature.SI))
                    problems.Add($"{where}: GetSatTemperature CoolProp={Number(tsat)} EngineeringFluids={Number(temperature.SI)}");
                if (!Close(psat, back.SI))
                    problems.Add($"{where}: GetSatPressure CoolProp={Number(psat)} EngineeringFluids={Number(back.SI)}");
            }
        }

        Assert.AreEqual(0, problems.Count, Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void SameConstantsAsCoolProp()
    {
        var problems = new List<string>();

        static double?[] Constants(Fluid f) =>
        [
            f.LimitTemperatureMin?.SI, f.LimitTemperatureMax?.SI, f.CriticalTemperature?.SI, f.CriticalPressure?.SI,
            f.LimitPressureMin?.SI, f.LimitPressureMax?.SI, f.T_freeze?.SI, f.FractionMin, f.FractionMax,
        ];
        string[] names = ["LimitTemperatureMin", "LimitTemperatureMax", "CriticalTemperature", "CriticalPressure", "LimitPressureMin", "LimitPressureMax", "T_freeze", "FractionMin", "FractionMax"];

        // The brines also before they have a fraction
        IEnumerable<(string Name, Func<Fluid> Create)> fluids = Cases.Select(c => (c.Name, c.Create))
            .Append(("MPG no fraction", () => new Fluid(FluidList.MixPropyleneGlycolAQ)))
            .Append(("MEG no fraction", () => new Fluid(FluidList.MixEthyleneGlycolAQ)))
            .Append(("MPG2 no fraction", () => new Fluid(FluidList.MixMelinderPropyleneGlycol)));

        try
        {
            foreach (var (name, create) in fluids)
            {
                // The constants are cached per fluid: empty the cache so that each engine is really asked
                Fluid.ClearCachedFluidConstants();
                double?[] expected = Engines.WithCoolProp(() => Constants(create()));

                Fluid.ClearCachedFluidConstants();
                Fluid fluid = create();
                double?[] actual = Constants(fluid);

                if (fluid.CoolPropStateIfCreated is not null)
                    problems.Add($"{name}: created a CoolProp state");

                for (int i = 0; i < names.Length; i++)
                {
                    // The limits must be the very same numbers: they are handed back to either engine
                    if (expected[i] != actual[i])
                        problems.Add($"{name}: {names[i]} CoolProp={expected[i]?.ToString("R", CultureInfo.InvariantCulture)} EngineeringFluids={actual[i]?.ToString("R", CultureInfo.InvariantCulture)}");
                }
            }
        }
        finally
        {
            Fluid.ClearCachedFluidConstants();
        }

        Assert.AreEqual(0, problems.Count, Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void FractionLimitsAreCheckedWithoutCoolProp()
    {
        FluidEngineCounts before = Counts("INCOMP::MEG");

        var brine = new Fluid(FluidList.MixEthyleneGlycolAQ);
        Assert.ThrowsException<ArgumentException>(() => brine.SetFraction(75));
        brine.SetFraction(35);
        brine.UpdatePT(Bar(2), C(5));

        FluidEngineCounts after = Counts("INCOMP::MEG");
        Assert.IsFalse(brine.FailState);
        Assert.IsNull(brine.CoolPropStateIfCreated);
        Assert.AreEqual(before.CoolPropStatesCreated, after.CoolPropStatesCreated);
        Assert.AreEqual(before.CoolPropUpdates, after.CoolPropUpdates);
    }

    [TestMethod]
    public void AFluidEngineeringFluidsHasNeverCreatesACoolPropState()
    {
        var water = new Fluid(FluidList.Water);
        water.UpdatePT(Bar(3), C(15));
        water.MassFlow = MassFlow.FromKilogramPerSecond(2);
        water.UpdatePH(water.Pressure, water.Enthalpy + SpecificEnergy.FromKilojoulePerKilogram(100));
        _ = water.AddPower(Power.FromKilowatt(50));
        _ = water.Tsat;
        water.UpdatePX(Bar(3), 0.5);
        _ = water.Tsat;
        _ = water.GasDensity;
        _ = water.LiquidDensity;
        _ = water.GetSatPressure(C(60));
        Fluid clone = water.Clone();
        clone.UpdateXT(1, C(90));

        Assert.IsFalse(water.FailState);
        Assert.IsFalse(clone.FailState);
        Assert.IsNull(water.CoolPropStateIfCreated);
        Assert.IsNull(clone.CoolPropStateIfCreated);
    }

    [TestMethod]
    public void AboveTheCriticalTemperatureYouGetTheCriticalPointWithoutCoolProp()
    {
        var failures = new List<string>();

        foreach (Case c in Cases)
        {
            if (IsBrine(c.Create()))
                continue;

            foreach (double quality in new[] { 0, 0.5, 1 })
            {
                Fluid reference = Engines.WithCoolProp(() =>
                {
                    Fluid f = c.Create();
                    f.UpdateXT(quality, f.CriticalTemperature + Temperature.FromKelvins(30));
                    return f;
                });

                Fluid classic = c.Create();
                classic.UpdateXT(quality, classic.CriticalTemperature + Temperature.FromKelvins(30));

                Fluid fast = c.Create();
                fast.UpdateXT(quality, Fast.Temperature.FromSI(fast.CriticalTemperature.SI + 30));

                foreach ((string name, Fluid fluid) in new[] { ("classic", classic), ("fast", fast) })
                {
                    string where = $"{c.Name} q={Number(quality)} {name}";

                    if (!fluid.FailState)
                        failures.Add($"{where}: FailState is false");
                    if (fluid.CoolPropStateIfCreated is not null)
                        failures.Add($"{where}: a CoolProp state was created");
                    if (fluid.Temperature != fluid.CriticalTemperature)
                        failures.Add($"{where}: temperature {Number(fluid.Temperature.SI)}, critical {Number(fluid.CriticalTemperature.SI)}");
                    if (Math.Abs(fluid.Pressure.SI - reference.Pressure.SI) > 1e-9 * reference.Pressure.SI)
                        failures.Add($"{where}: pressure {Number(fluid.Pressure.SI)}, CoolProp {Number(reference.Pressure.SI)}");
                    // The critical isotherm is flat: (Pc, Tc) gives a density ~1e-4 from CoolProp's critical density
                    if (Math.Abs(fluid.Density.SI - reference.Density.SI) > 1e-3 * reference.Density.SI)
                        failures.Add($"{where}: density {Number(fluid.Density.SI)}, CoolProp {Number(reference.Density.SI)}");
                    if (fluid.Quality != reference.Quality)
                        failures.Add($"{where}: quality {Number(fluid.Quality)}, CoolProp {Number(reference.Quality)}");
                }
            }
        }

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
    }

    [TestMethod]
    public void AFluidEngineeringFluidsDoesNotHaveUsesCoolProp()
    {
        var fluid = new Fluid(FluidList.Xenon);
        fluid.UpdatePT(Fast.Pressure.FromBar(5), Fast.Temperature.FromDegreeCelsius(40));

        Assert.IsFalse(fluid.FailState);
        Assert.AreEqual(0, fluid.EngineeringFluidsUpdateCount);
        Assert.IsNotNull(fluid.CoolPropStateIfCreated);
    }

    [TestMethod]
    public void IncompressibleWaterIsNotHelmholtzWater()
    {
        // INCOMP::Water is another model than HEOS::Water - it must stay with CoolProp
        var fluid = new Fluid(FluidList.InCompWater);
        fluid.UpdatePT(Fast.Pressure.FromBar(2), Fast.Temperature.FromDegreeCelsius(20));

        Assert.IsFalse(fluid.FailState);
        Assert.AreEqual(0, fluid.EngineeringFluidsUpdateCount);
    }

    [TestMethod]
    public void ANewFractionGivesANewBrine()
    {
        Fluid coolProp = Engines.WithCoolProp(() =>
        {
            Fluid fluid = Brine(FluidList.MixPropyleneGlycolAQ, 45);
            fluid.UpdatePT(Bar(2), C(10));
            return fluid;
        });

        var engineeringFluids = Brine(FluidList.MixPropyleneGlycolAQ, 30);
        engineeringFluids.UpdatePT(Fast.Pressure.FromBar(2), Fast.Temperature.FromDegreeCelsius(10));
        engineeringFluids.SetFraction(45);
        engineeringFluids.UpdatePT(Fast.Pressure.FromBar(2), Fast.Temperature.FromDegreeCelsius(10));

        Assert.AreEqual(2, engineeringFluids.EngineeringFluidsUpdateCount);
        Assert.AreEqual(coolProp.Density.SI, engineeringFluids.Density.SI, coolProp.Density.SI * RelTol);
        Assert.AreEqual(coolProp.Cp.SI, engineeringFluids.Cp.SI, coolProp.Cp.SI * RelTol);
        Assert.AreEqual(coolProp.T_freeze.SI, engineeringFluids.T_freeze.SI, coolProp.T_freeze.SI * RelTol);
    }

    [TestMethod]
    public void ANewMediaGivesANewFluid()
    {
        Fluid coolProp = Engines.WithCoolProp(() =>
        {
            var fluid = new Fluid(FluidList.CO2);
            fluid.UpdatePT(Bar(20), C(20));
            return fluid;
        });

        var engineeringFluids = new Fluid(FluidList.Water);
        engineeringFluids.UpdatePT(Fast.Pressure.FromBar(2), Fast.Temperature.FromDegreeCelsius(10));
        engineeringFluids.SetNewMedia(Fluid.FluidListToMediaType(FluidList.CO2));
        engineeringFluids.UpdatePT(Fast.Pressure.FromBar(20), Fast.Temperature.FromDegreeCelsius(20));

        Assert.AreEqual(2, engineeringFluids.EngineeringFluidsUpdateCount);
        Assert.AreEqual(coolProp.Density.SI, engineeringFluids.Density.SI, coolProp.Density.SI * RelTol);
        Assert.AreEqual(coolProp.CriticalPressure.SI, engineeringFluids.CriticalPressure.SI);
    }

    [TestMethod]
    public void BrineBelowItsFreezingPointFailsAsInCoolProp()
    {
        Fluid coolProp = Engines.WithCoolProp(() =>
        {
            Fluid fluid = Brine(FluidList.MixEthyleneGlycolAQ, 30);
            fluid.UpdatePT(Bar(2), C(-18));
            return fluid;
        });

        var engineeringFluids = Brine(FluidList.MixEthyleneGlycolAQ, 30);
        engineeringFluids.UpdatePT(Fast.Pressure.FromBar(2), Fast.Temperature.FromDegreeCelsius(-18));

        Assert.IsTrue(coolProp.FailState);
        Assert.IsTrue(engineeringFluids.FailState);
    }

    [TestMethod]
    public void OneFluidCanBeSwitchedOff()
    {
        try
        {
            Fluid.UseEngineeringFluidsFor(FluidList.Water, false);

            var water = new Fluid(FluidList.Water);
            water.UpdatePT(Fast.Pressure.FromBar(3), Fast.Temperature.FromDegreeCelsius(15));
            var co2 = new Fluid(FluidList.CO2);
            co2.UpdatePT(Fast.Pressure.FromBar(20), Fast.Temperature.FromDegreeCelsius(20));

            Assert.IsFalse(water.FailState);
            Assert.AreEqual(0, water.EngineeringFluidsUpdateCount, "Switched off, CoolProp should do the update");
            Assert.AreEqual(1, co2.EngineeringFluidsUpdateCount, "Only water was switched off");
            Assert.IsTrue(Fluid.UseEngineeringFluidsForAmmonia);
        }
        finally
        {
            Fluid.UseEngineeringFluidsFor(FluidList.Water, true);
        }

        var again = new Fluid(FluidList.Water);
        again.UpdatePT(Fast.Pressure.FromBar(3), Fast.Temperature.FromDegreeCelsius(15));
        Assert.AreEqual(1, again.EngineeringFluidsUpdateCount);
    }

    [TestMethod]
    public void AllCanBeSwitchedOff()
    {
        try
        {
            Fluid.UseEngineeringFluids = false;

            var water = new Fluid(FluidList.Water);
            water.UpdatePT(Fast.Pressure.FromBar(3), Fast.Temperature.FromDegreeCelsius(15));

            Assert.IsFalse(water.FailState);
            Assert.AreEqual(0, water.EngineeringFluidsUpdateCount);
        }
        finally
        {
            Fluid.UseEngineeringFluids = true;
        }
    }

    [TestMethod]
    public void StatisticsCountEachEngine()
    {
        const string name = "HEOS::R134A";
        FluidEngineCounts before = Counts(name);

        var fluid = new Fluid(FluidList.R134a);
        fluid.UpdatePT(Fast.Pressure.FromBar(2), Fast.Temperature.FromDegreeCelsius(30));   // EngineeringFluids
        fluid.UpdatePT(Bar(2), C(35));                                                      // EngineeringFluids
        FluidEngineCounts afterEngineeringFluids = Counts(name);

        Engines.WithCoolProp(() => fluid.UpdatePT(Bar(2), C(30)));                          // CoolProp: one state, one update
        FluidEngineCounts afterCoolProp = Counts(name);

        Assert.AreEqual(2, afterEngineeringFluids.EngineeringFluidsUpdates - before.EngineeringFluidsUpdates);
        Assert.AreEqual(0, afterEngineeringFluids.CoolPropUpdates - before.CoolPropUpdates, "The updates must not reach CoolProp");
        Assert.AreEqual(1, afterCoolProp.CoolPropUpdates - afterEngineeringFluids.CoolPropUpdates);
        Assert.AreEqual(1, afterCoolProp.CoolPropStatesCreated - afterEngineeringFluids.CoolPropStatesCreated);
        Assert.AreEqual(0, afterCoolProp.EngineeringFluidsFallbacks - before.EngineeringFluidsFallbacks);
        Assert.IsTrue(FluidEngineStatistics.EngineeringFluidsUpdates >= afterCoolProp.EngineeringFluidsUpdates);
    }

    [TestMethod]
    public void StatisticsCountAFallback()
    {
        const string name = "HEOS::N-PROPANE";
        FluidEngineCounts before = Counts(name);

        // Far below the triple point: EngineeringFluids throws, CoolProp is asked and fails too
        var fluid = new Fluid(FluidList.nPropane);
        fluid.UpdatePT(Fast.Pressure.FromBar(1), Fast.Temperature.FromKelvins(20));

        FluidEngineCounts after = Counts(name);
        Assert.IsTrue(fluid.FailState);
        Assert.AreEqual(1, after.EngineeringFluidsFallbacks - before.EngineeringFluidsFallbacks);
        Assert.AreEqual(0, after.EngineeringFluidsFallbacksSolvedByCoolProp - before.EngineeringFluidsFallbacksSolvedByCoolProp);
        Assert.AreEqual(1, after.CoolPropUpdates - before.CoolPropUpdates);
    }

    // A fluid nothing has been counted for yet has no entry
    private static FluidEngineCounts Counts(string name) =>
        FluidEngineStatistics.ByFluid().TryGetValue(name, out FluidEngineCounts counts) ? counts : new FluidEngineCounts(0, 0, 0, 0, 0);
}
#endif

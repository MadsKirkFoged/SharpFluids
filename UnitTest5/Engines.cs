using SharpFluids;
using System;

namespace UnitsTests;

/// <summary>
/// On net10.0 SharpFluids calculates the fluids EngineeringFluids has with it instead of CoolProp; the other targets only have CoolProp.
/// The two agree to about 1e-10, but not where CoolProp returns a marker instead of a value. Tests that hit one of those places, or that
/// need CoolProp as the reference, use this.
/// </summary>
internal static class Engines
{
#if NET10_0_OR_GREATER
    public const bool EngineeringFluids = true;
#else
    public const bool EngineeringFluids = false;
#endif

    /// <summary>
    /// The quality of a single-phase state after an update from density-enthalpy, density-entropy or enthalpy-entropy:
    /// CoolProp leaves 10000 there, EngineeringFluids -1 (as CoolProp itself does after the other updates)
    /// </summary>
    public static double SinglePhaseQualityAfterDensityUpdate => EngineeringFluids ? -1 : 10000;

    /// <summary>Runs <paramref name="action"/> with CoolProp doing everything, also on net10.0</summary>
    public static void WithCoolProp(Action action) => WithCoolProp(() => { action(); return 0; });

    /// <summary>Runs <paramref name="function"/> with CoolProp doing everything, also on net10.0</summary>
    public static T WithCoolProp<T>(Func<T> function)
    {
#if NET10_0_OR_GREATER
        bool before = Fluid.UseEngineeringFluids;
        Fluid.UseEngineeringFluids = false;
        try
        {
            return function();
        }
        finally
        {
            Fluid.UseEngineeringFluids = before;
        }
#else
        return function();
#endif
    }
}

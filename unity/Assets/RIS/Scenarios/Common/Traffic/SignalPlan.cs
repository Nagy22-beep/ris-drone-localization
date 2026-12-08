using System;

namespace RIS.Scenarios.Traffic
{
    public enum SignalState { Red, Amber, Green }

    /// <summary>Fixed cycle of one crossing as a function of the simulation time: main street and cross street in turn.</summary>
    public sealed class SignalPlan
    {
        public readonly double MainGreenS, CrossGreenS, AmberS, AllRedS;
        /// <summary>A time at which the main street turns green.</summary>
        public readonly double Offset;

        public SignalPlan(double offset, double mainGreenS, double crossGreenS, double amberS = 3, double allRedS = 4)
        {
            if (!(mainGreenS > 0) || !(crossGreenS > 0) || !(amberS > 0) || !(allRedS >= 0)) throw new ArgumentOutOfRangeException(nameof(mainGreenS));
            Offset = offset; MainGreenS = mainGreenS; CrossGreenS = crossGreenS; AmberS = amberS; AllRedS = allRedS;
        }

        public double CycleS => MainGreenS + CrossGreenS + 2 * (AmberS + AllRedS);

        /// <summary>A time at which the main street turns red (then every cycle).</summary>
        public double MainRedAt => Offset + MainGreenS + AmberS;

        /// <summary>How long the main street stays red.</summary>
        public double MainRedS => CycleS - MainGreenS - AmberS;

        public SignalState StateAt(bool mainStreet, double t)
        {
            double u = (t - Offset) % CycleS;
            if (u < 0) u += CycleS;
            if (!mainStreet)
            {
                u -= MainGreenS + AmberS + AllRedS;
                if (u < 0) return SignalState.Red;
            }
            double green = mainStreet ? MainGreenS : CrossGreenS;
            return u < green ? SignalState.Green : u < green + AmberS ? SignalState.Amber : SignalState.Red;
        }
    }
}

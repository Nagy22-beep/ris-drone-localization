namespace RIS.Runtime.Sensors
{
    /// <summary>Obstacles whose place is a known function of the simulation time.</summary>
    public interface IMovingObstacles
    {
        void PlaceAt(double t);
        /// <summary>Back to the current clock time.</summary>
        void PlaceNow();
    }
}

using System.Collections.Generic;
using RIS.Core.Tracking;
using RIS.Runtime.Export;
using RIS.UI.Charts;
using UnityEngine;

namespace RIS.UI.Compare
{
    /// <summary>What one run of a comparison did since both run: figures as on the dashboard and the error of every window.</summary>
    public sealed class CompareData
    {
        private readonly List<double> _errors = new List<double>();

        public readonly string Name;
        public readonly Color Color;
        public readonly KpiFigures Figures = new KpiFigures();
        /// <summary>Position error of the track over the mission time [m].</summary>
        public readonly ChartSeries Error;
        public IReadOnlyList<double> Errors => _errors;

        public CompareData(string name, Color color)
        {
            Name = name;
            Color = color;
            Error = new ChartSeries(name, color);
        }

        public void Clear()
        {
            Figures.Reset();
            Error.Clear();
            _errors.Clear();
        }

        public void Add(WindowRecord r)
        {
            Figures.Add(r);
            Error.Add(r.THat, r.ErrFilt);
            _errors.Add(r.ErrFilt);
        }
    }
}

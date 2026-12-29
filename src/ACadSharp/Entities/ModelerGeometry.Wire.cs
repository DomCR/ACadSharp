using CSMath;
using System.Collections.Generic;

namespace ACadSharp.Entities;

public abstract partial class ModelerGeometry
{
	/// <summary>
	/// Represents a wire (edge curve) of the modeler geometry, stored as a polyline with an optional transformation.
	/// </summary>
	public class Wire
	{
		/// <summary>
		/// Index of the ACIS entity this wire is associated with.
		/// </summary>
		public int AcisIndex { get; set; }

		/// <summary>
		/// Indicates whether a transformation is present and should be applied to the wire.
		/// </summary>
		public bool ApplyTransformPresent { get; set; }

		/// <summary>
		/// Color of the wire.
		/// </summary>
		public Color Color { get; set; }

		/// <summary>
		/// Indicates whether the transformation includes a reflection.
		/// </summary>
		public bool HasReflection { get; set; }

		/// <summary>
		/// Indicates whether the transformation includes a rotation.
		/// </summary>
		public bool HasRotation { get; set; }

		/// <summary>
		/// Indicates whether the transformation includes a shear.
		/// </summary>
		public bool HasShear { get; set; }

		/// <summary>
		/// Points that define the wire.
		/// </summary>
		public List<XYZ> Points { get; private set; } = new List<XYZ>();

		/// <summary>
		/// Scale factor of the transformation.
		/// </summary>
		public double Scale { get; set; }

		/// <summary>
		/// Graphics selection marker of the wire.
		/// </summary>
		public int SelectionMarker { get; set; }

		/// <summary>
		/// Translation vector of the transformation.
		/// </summary>
		public XYZ Translation { get; set; }

		/// <summary>
		/// Type of the wire.
		/// </summary>
		public byte Type { get; set; }

		/// <summary>
		/// X axis of the transformation.
		/// </summary>
		public XYZ XAxis { get; set; }

		/// <summary>
		/// Y axis of the transformation.
		/// </summary>
		public XYZ YAxis { get; set; }

		/// <summary>
		/// Z axis of the transformation.
		/// </summary>
		public XYZ ZAxis { get; set; }

		/// <summary>
		/// Creates a copy of this wire with its own list of points.
		/// </summary>
		/// <returns>The cloned wire.</returns>
		public Wire Clone()
		{
			Wire clone = (Wire)this.MemberwiseClone();
			clone.Points = new List<XYZ>(this.Points);
			return clone;
		}
	}
}
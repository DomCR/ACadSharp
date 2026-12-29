using CSMath;
using System.Collections.Generic;
using System.Linq;

namespace ACadSharp.Entities;

public abstract partial class ModelerGeometry
{
	/// <summary>
	/// Represents a silhouette of the modeler geometry as seen from a specific viewport, made of a set of wires.
	/// </summary>
	public class Silhouette
	{
		/// <summary>
		/// Direction of the viewport, from the target to the camera.
		/// </summary>
		public XYZ ViewportDirectionFromTarget { get;  set; }

		/// <summary>
		/// Identifier of the viewport the silhouette belongs to.
		/// </summary>
		public long ViewportId { get;  set; }

		/// <summary>
		/// Indicates whether the viewport uses a perspective projection.
		/// </summary>
		public bool ViewportPerspective { get;  set; }

		/// <summary>
		/// Target point of the viewport.
		/// </summary>
		public XYZ ViewportTarget { get;  set; }

		/// <summary>
		/// Up direction of the viewport.
		/// </summary>
		public XYZ ViewportUpDirection { get;  set; }

		/// <summary>
		/// Wires that compose the silhouette.
		/// </summary>
		public List<Wire> Wires { get; private set; } = new();

		/// <summary>
		/// Creates a copy of this silhouette, including a clone of each of its wires.
		/// </summary>
		/// <returns>The cloned silhouette.</returns>
		public Silhouette Clone()
		{
			var clone = (Silhouette)this.MemberwiseClone();
			clone.Wires = new List<Wire>(this.Wires.Select(w => w.Clone()));
			return clone;
		}
	}
}
using ACadSharp.Attributes;
using ACadSharp.Extensions;
using ACadSharp.Tables;
using CSMath;
using System;

namespace ACadSharp.Entities;

/// <summary>
/// Represents a <see cref="Shape"/> entity.
/// </summary>
/// <remarks>
/// Object name <see cref="DxfFileToken.EntityShape"/> <br/>
/// Dxf class name <see cref="DxfSubclassMarker.Shape"/>
/// </remarks>
[DxfName(DxfFileToken.EntityShape)]
[DxfSubClass(DxfSubclassMarker.Shape)]
public class Shape : Entity, IOrientable
{
	/// <summary>
	/// Insertion point (in WCS).
	/// </summary>
	[DxfCodeValue(10, 20, 30)]
	public XYZ InsertionPoint { get; set; }

	/// <inheritdoc/>
	[DxfCodeValue(210, 220, 230)]
	public XYZ Normal { get; set; } = XYZ.AxisZ;

	/// <inheritdoc/>
	public override string ObjectName => DxfFileToken.EntityShape;

	/// <inheritdoc/>
	public override ObjectType ObjectType => ObjectType.SHAPE;

	/// <summary>
	/// Oblique angle.
	/// </summary>
	[DxfCodeValue(DxfReferenceType.IsAngle, 51)]
	public double ObliqueAngle { get; set; } = 0;

	/// <summary>
	/// Relative X scale factor.
	/// </summary>
	[DxfCodeValue(41)]
	public double RelativeXScale { get; set; } = 1;

	/// <summary>
	/// Rotation angle.
	/// </summary>
	[DxfCodeValue(DxfReferenceType.IsAngle, 50)]
	public double Rotation { get; set; } = 0;

	/// <summary>
	/// Text style of the shape file that holds the shape.
	/// </summary>
	/// <remarks>
	/// DXF does not reference the style: AutoCAD finds the shape by <see cref="ShapeName"/> in the loaded shape files.
	/// </remarks>
	[DxfCodeValue(DxfReferenceType.Name, 2)]
	public TextStyle ShapeStyle
	{
		get { return this._style; }
		set
		{
			if (value == null || !value.IsShapeFile)
			{
				throw new ArgumentNullException(nameof(value));
			}

			this._style = this.updateTableEntry(value, s => this._style = s, this.Document?.TextStyles);
		}
	}

	/// <summary>
	/// Size.
	/// </summary>
	[DxfCodeValue(40)]
	public double Size { get; set; } = 1.0;

	/// <inheritdoc/>
	public override string SubclassMarker => DxfSubclassMarker.Shape;

	/// <summary>
	/// Thickness.
	/// </summary>
	[DxfCodeValue(39)]
	public double Thickness { get; set; } = 0.0;

	/// <summary>
	/// Name of the shape in its shape file (DXF group 2).
	/// </summary>
	/// <remarks>
	/// DXF stores the shape by name and DWG by <see cref="ShapeIndex"/>; the shape file (SHX) maps one to the other.
	/// A shape read from DWG has no name unless it is resolved from the shape file.
	/// </remarks>
	public string ShapeName { get; set; }

	/// <summary>
	/// Number of the shape in the shape file of <see cref="ShapeStyle"/> (DWG).
	/// </summary>
	public ushort ShapeIndex { get; set; }

	private TextStyle _style;

	/// <summary>
	/// Initializes a shape by the <see cref="TextStyle"/>
	/// </summary>
	/// <param name="textStyle">Text style with the flag <see cref="TextStyle.IsShapeFile"/></param>
	public Shape(TextStyle textStyle)
	{
		this.ShapeStyle = textStyle;
	}

	internal Shape() : base()
	{
	}

	/// <inheritdoc/>
	public override void ApplyTransform(Transform transform)
	{
		this.Normal = this.transformNormal(transform, this.Normal);
		this.InsertionPoint = transform.ApplyTranslation(this.InsertionPoint);
	}

	/// <inheritdoc/>
	public override CadObject Clone()
	{
		Shape clone = (Shape)base.Clone();

		if (this.ShapeStyle != null)
		{
			clone.ShapeStyle = (TextStyle)this.ShapeStyle.Clone();
		}

		return clone;
	}

	/// <inheritdoc/>
	public override BoundingBox GetBoundingBox()
	{
		return new BoundingBox(this.InsertionPoint);
	}

	internal override void AssignDocument(CadDocument doc)
	{
		base.AssignDocument(doc);

		this._style = this.updateTableEntry(this._style, s => this._style = s, doc?.TextStyles);
	}

	internal override void UnassignDocument()
	{
		this.Document.TextStyles.RemoveReference(this._style?.Name, this);

		base.UnassignDocument();

		this._style = this._style?.CloneTyped();
	}
}
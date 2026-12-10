using ACadSharp.Attributes;
using ACadSharp.Extensions;
using ACadSharp.Tables;

namespace ACadSharp.Objects;

public partial class TableStyle
{
	/// <summary>
	/// Represents the content format settings for a table cell in AutoCAD. This class encapsulates various properties that define how the content of a cell is formatted, including alignment, color, rotation, scale, text style, and value formatting.
	/// </summary>
	public class ContentFormat
	{
		/// <summary>
		/// Gets or sets the alignment code for the cell content.
		/// </summary>
		/// <remarks>
		/// This is a bit-coded value that defines the horizontal and vertical alignment
		/// of the content within the cell.
		/// </remarks>
		[DxfCodeValue(94)]
		public int Alignment { get; set; }

		/// <summary>
		/// Gets or sets the content color.
		/// </summary>
		[DxfCodeValue(62)]
		public Color Color { get; set; }

		/// <summary>
		/// Gets or sets a value indicating whether this content format contains data.
		/// </summary>
		[DxfCodeValue(170)]
		public bool HasData { get; set; }

		/// <summary>
		/// Gets the linked table data that owns the current instance.
		/// </summary>
		public virtual CadObject Owner
		{
			get { return this._owner; }
			internal set
			{
				this._owner = value;

				if (this._owner == null)
				{
					this._textStyle = this._textStyle?.CloneTyped();
				}
			}
		}

		/// <summary>
		/// Gets or sets the property flags for the content format.
		/// </summary>
		[DxfCodeValue(90)]
		public int PropertyFlags { get; set; }

		/// <summary>
		/// Gets or sets the property override flags for the cell style.
		/// </summary>
		[DxfCodeValue(91)]
		public CellStylePropertyFlags PropertyOverrideFlags { get; set; }

		/// <summary>
		/// Gets or sets the rotation angle of the content.
		/// </summary>
		[DxfCodeValue(DxfReferenceType.IsAngle, 40)]
		public double Rotation { get; set; }

		/// <summary>
		/// Gets or sets the scale applied to the content.
		/// </summary>
		[DxfCodeValue(144)]
		public double Scale { get; set; } = 1.0d;

		/// <summary>
		/// Gets or sets the text height for the content.
		/// </summary>
		[DxfCodeValue(140)]
		public double TextHeight { get; set; } = 0.18;

		/// <summary>
		/// Gets or sets the text style used by the content.
		/// </summary>
		//[DxfCodeValue(DxfReferenceType.Handle, 340)]
		[DxfCodeValue(DxfReferenceType.Name, 7)]
		public TextStyle TextStyle
		{
			get
			{
				if (this.Owner?.Document != null
					&& this._textStyle != null
					&& this.Owner.Document.TextStyles.TryGetValue(this._textStyle.Name, out var textStyle))
				{
					this._textStyle = textStyle;
				}
				else if (this.Owner?.Document != this._textStyle?.Document)
				{
					this._textStyle = this._textStyle?.CloneTyped();
				}

				return this._textStyle;
			}
			set
			{
				if (this.Owner?.Document != null)
				{
					this._textStyle = this.Owner.Document.TextStyles.TryAdd(value);
				}
				else
				{
					this._textStyle = value;
				}
			}
		}

		/// <summary>
		/// Gets or sets the value data type.
		/// </summary>
		[DxfCodeValue(92)]
		public int ValueDataType { get; set; } = 512;

		/// <summary>
		/// Gets or sets the value format string.
		/// </summary>
		[DxfCodeValue(300)]
		public string ValueFormatString { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets the value unit type.
		/// </summary>
		[DxfCodeValue(93)]
		public int ValueUnitType { get; set; }

		private CadObject _owner;

		private TextStyle _textStyle = TextStyle.Default;

		/// <summary>
		/// Creates a copy of the current <see cref="ContentFormat"/> instance.
		/// </summary>
		/// <remarks>Performs a memberwise copy and then clones the text style to avoid sharing the same
		/// <c>TextStyle</c> reference.</remarks>
		/// <returns>A new <see cref="ContentFormat"/> instance with the same values as the current instance, with <c>Owner</c> set to
		/// <see langword="null"/> and a cloned <c>TextStyle</c>.</returns>
		public ContentFormat Clone()
		{
			ContentFormat clone = this.MemberwiseClone() as ContentFormat;
			clone.Owner = null;

			return clone;
		}
	}
}
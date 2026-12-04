using ACadSharp.Attributes;
using ACadSharp.Entities;
using ACadSharp.XData;
using System.Linq;

namespace ACadSharp.Tables;

/// <summary>
/// Represents a <see cref="TextStyle"/> entry.
/// </summary>
/// <remarks>
/// Object name <see cref="DxfFileToken.TableStyle"/> <br/>
/// Dxf class name <see cref="DxfSubclassMarker.TextStyle"/>
/// </remarks>
[DxfName(DxfFileToken.TableStyle)]
[DxfSubClass(DxfSubclassMarker.TextStyle)]
public class TextStyle : TableEntry
{
	/// <summary>
	/// Default text style.
	/// </summary>
	public static TextStyle Default { get { return new TextStyle(DefaultName); } }

	/// <summary>
	/// Big-font file name, blank if none.
	/// </summary>
	[DxfCodeValue(4)]
	public string BigFontFilename { get; set; }

	/// <summary>
	/// Primary font file name.
	/// </summary>
	[DxfCodeValue(3)]
	public string Filename { get; set; } = string.Empty;

	/// <summary>
	/// Style state flags.
	/// </summary>
	public new StyleFlags Flags { get { return (StyleFlags)base.Flags; } set { base.Flags = (StandardFlags)value; } }

	/// <summary>
	/// Fixed text height; 0 if not fixed
	/// </summary>
	[DxfCodeValue(40)]
	public double Height { get; set; }

	/// <summary>
	/// Flag that indicates weather this <see cref="TextStyle"/> is linked to a Shape file
	/// </summary>
	public bool IsShapeFile { get { return this.Flags.HasFlag(StyleFlags.IsShape); } }

	/// <summary>
	/// Last height used
	/// </summary>
	[DxfCodeValue(42)]
	public double LastHeight { get; set; }

	/// <summary>
	/// Mirror flags.
	/// </summary>
	[DxfCodeValue(71)]
	public TextMirrorFlag MirrorFlag { get; set; } = TextMirrorFlag.None;

	/// <inheritdoc/>
	public override string ObjectName => DxfFileToken.TableStyle;

	/// <inheritdoc/>
	public override ObjectType ObjectType => ObjectType.STYLE;

	/// <summary>
	/// Specifies the oblique angle of the object.
	/// </summary>
	/// <value>
	/// The angle in radians within the range of -85 to +85 degrees. A positive angle denotes a lean to the right; a negative value will have 2*PI added to it to convert it to its positive equivalent.
	/// </value>
	[DxfCodeValue(DxfReferenceType.IsAngle, 50)]
	public double ObliqueAngle { get; set; } = 0.0;

	/// <inheritdoc/>
	public override string SubclassMarker => DxfSubclassMarker.TextStyle;

	/// <summary>
	/// A long value which contains a true-type font’s pitch and family, character set, and italic and bold flags
	/// </summary>
	[DxfCodeValue(DxfReferenceType.Optional, 1071)]
	public FontFlags TrueType { get; set; } = FontFlags.Regular;

	/// <summary>
	/// Width factor
	/// </summary>
	[DxfCodeValue(41)]
	public double Width { get; set; } = 1.0;

	public const string DefaultName = "Standard";

	/// <inheritdoc/>
	public TextStyle(string name) : base(name) { }

	/// <inheritdoc/>
	public override CadObject Clone()
	{
		TextStyle clone = (TextStyle)base.Clone();
		if (this.ExtendedData.TryGet(AppId.DefaultName, out ExtendedData fontData))
		{
			clone.ExtendedData.Add(AppId.DefaultName, new ExtendedData(fontData.Records.Select(record => record.CloneRecord())));
		}

		return clone;
	}

	internal TextStyle() : base()
	{
	}
}
namespace ACadSharp.IO;

/// <summary>
/// Configuration for reading DWG files.
/// </summary>
public class DwgReaderConfiguration : CadReaderConfiguration
{
	/// <summary>
	/// If set to false the reader will skip the summary info section.
	/// </summary>
	/// <value>
	/// default: true
	/// </value>
	public bool ReadSummaryInfo { get; set; } = true;

	/// <summary>
	/// If set to true, supported native TCH_TEXT entities are retained as read-only
	/// <see cref="Entities.TchText"/> carriers instead of unknown entities.
	/// Only the verified text value, height and rotation fields are decoded;
	/// other private payload fields are not interpreted.
	/// </summary>
	/// <value>
	/// default: false
	/// </value>
	public bool ReadTchTextEntities { get; set; } = false;

	/// <summary>
	/// If set to true, supported native TCH_MTEXT entities are retained as
	/// read-only <see cref="Entities.TchMText"/> carriers instead of unknown
	/// entities. Only the raw native text stream is decoded; other private
	/// payload fields are not interpreted.
	/// </summary>
	/// <value>
	/// default: false
	/// </value>
	public bool ReadTchMTextEntities { get; set; } = false;
}

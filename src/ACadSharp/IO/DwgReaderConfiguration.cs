namespace ACadSharp.IO;

/// <summary>
/// Configuration for reading DWG files.
/// </summary>
public class DwgReaderConfiguration : CadReaderConfiguration
{
	/// <summary>
	/// Create the defaults at the end of the reading operation.
	/// </summary>
	/// <value>
	/// default: false
	/// </value>
	public bool CreateDefaults { get; set; } = false;

	/// <summary>
	/// If set to false the reader will skip the summary info section.
	/// </summary>
	/// <value>
	/// default: true
	/// </value>
	public bool ReadSummaryInfo { get; set; } = true;
}

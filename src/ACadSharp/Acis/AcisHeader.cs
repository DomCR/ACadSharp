using System;

namespace ACadSharp.Acis;

/// <summary>
/// Header of an ACIS save file.
/// </summary>
public class AcisHeader
{
	/// <summary>
	/// Encoded version number, 712 is release 7.1.2.
	/// </summary>
	public int Version { get; set; }

	/// <summary>
	/// Total number of saved data records, or zero.
	/// </summary>
	public int RecordCount { get; set; }

	/// <summary>
	/// Number of entities in the original entity list that were saved.
	/// </summary>
	public int EntityCount { get; set; }

	/// <summary>
	/// The least significant bit indicates whether history has been saved.
	/// </summary>
	public int HasHistoryData { get; set; }

	/// <summary>
	/// Product that produced the file.
	/// </summary>
	public string ProductId { get; set; }

	/// <summary>
	/// ACIS version that produced the file, including the platform.
	/// </summary>
	public string AcisVersion { get; set; }

	/// <summary>
	/// Date the file was produced, in C ctime format.
	/// </summary>
	public DateTime Date { get; set; }

	/// <summary>
	/// Number of millimeters represented by each unit in the model.
	/// </summary>
	public double UnitScale { get; set; }

	/// <summary>
	/// Value of resabs when the file was produced.
	/// </summary>
	public double AbsoluteResolution { get; set; }

	/// <summary>
	/// Value of resnor when the file was produced.
	/// </summary>
	public double NormalResolution { get; set; }
}

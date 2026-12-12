namespace ACadSharp.Objects
{
	/// <summary>
	/// Kind of the sub-entity a reference points to (the values AutoCAD stores).
	/// </summary>
	public enum SubentType : short
	{
		Unknown = 0,

		Face = 1,

		Edge = 2,

		Vertex = 3
	}
}
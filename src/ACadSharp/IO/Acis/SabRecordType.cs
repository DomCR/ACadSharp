namespace ACadSharp.IO.Acis;

public enum SabRecordType : byte
{
	HistoryId = 0,

	Reserved1 = 1,

	Reserved2 = 2,

	Reserved3 = 3,

	Int32 = 4,

	Reserved5 = 5,

	Double = 6,

	ShortString = 7,

	MediumString = 8,

	LongString = 9,

	BooleanTrue = 10,

	BooleanFalse = 11,

	EntityReference = 12,

	TypeName = 13,

	TypeNameContinuation = 14,

	OpenBrace = 15,

	CloseBrace = 16,

	Terminator = 17,

	SatTextEscape = 18,

	Point3D = 19,

	Vector3D = 20,

	Enum = 21,

	Int64 = 22
}
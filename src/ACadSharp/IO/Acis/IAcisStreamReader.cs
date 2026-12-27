using ACadSharp.Acis;
using CSMath;

namespace ACadSharp.IO.Acis;

internal interface IAcisStreamReader
{
	double ReadDouble();

	int ReadEntityReferenceIndex();

	string ReadEntityType();

	bool ReadFlag(string trueToken, string falseToken);

	void ReadHeader(AcisHeader header);

	int ReadInt32();

	void ReadListTerminator();

	string ReadString();

	XYZ ReadXYZ();
}
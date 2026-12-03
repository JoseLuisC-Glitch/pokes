using System.Text;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public interface IAppendToBuilderRun : IFormattedRun, ISearchTreePayload
{
	void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth);

	void Clear(IDataModel model, ModelDelta changeToken, int start, int length);
}

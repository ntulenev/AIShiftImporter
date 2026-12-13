namespace AIShiftImporter.Abstractions;

/// <summary>Returns tool results to the active session without requesting new model steps.</summary>
public interface IToolReplies : ISheetReply, IEmployeeReply
{
}

namespace FlowBoardAPI.Models;

public class Board
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ICollection<Column> Columns { get; set; } = new List<Column>();
}

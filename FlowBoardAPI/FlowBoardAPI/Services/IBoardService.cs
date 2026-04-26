using FlowBoardAPI.DTOs;

namespace FlowBoardAPI.Services;

public interface IBoardService
{
    System.Threading.Tasks.Task<BoardDto?> GetBoardAsync(int id);
}

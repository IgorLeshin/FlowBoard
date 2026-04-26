using FlowBoardAPI.DTOs;

namespace FlowBoardAPI.Services;

public interface ITaskService
{
    System.Threading.Tasks.Task<TaskDto?> CreateTaskAsync(CreateTaskRequest request);
    System.Threading.Tasks.Task<TaskDto?> UpdateTaskAsync(int id, UpdateTaskRequest request);
    System.Threading.Tasks.Task<TaskDto?> MoveTaskAsync(int id, MoveTaskRequest request);
    System.Threading.Tasks.Task<bool> DeleteTaskAsync(int id);
}

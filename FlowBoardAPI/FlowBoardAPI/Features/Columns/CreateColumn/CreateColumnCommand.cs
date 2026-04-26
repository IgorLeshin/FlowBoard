using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Columns.CreateColumn;

public record CreateColumnCommand(string Name, int BoardId, int? Position) : IRequest<ColumnDto>;

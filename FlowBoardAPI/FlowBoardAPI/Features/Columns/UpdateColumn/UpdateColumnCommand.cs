using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Columns.UpdateColumn;

public record UpdateColumnCommand(string Name, int Id = 0) : IRequest<ColumnDto?>;

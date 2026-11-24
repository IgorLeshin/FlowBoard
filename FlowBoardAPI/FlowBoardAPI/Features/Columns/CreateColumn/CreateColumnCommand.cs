using System.ComponentModel.DataAnnotations;
using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Columns.CreateColumn;

public record CreateColumnCommand(
    [Required, StringLength(BoardTextLimits.ColumnNameMaxLength, MinimumLength = 1)] string Name, int BoardId, int? Position) : IRequest<ColumnDto>;

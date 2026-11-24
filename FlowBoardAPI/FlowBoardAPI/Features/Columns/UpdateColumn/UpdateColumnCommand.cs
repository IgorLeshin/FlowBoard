using System.ComponentModel.DataAnnotations;
using FlowBoardAPI.DTOs;
using MediatR;

namespace FlowBoardAPI.Features.Columns.UpdateColumn;

public record UpdateColumnCommand(
    [Required, StringLength(BoardTextLimits.ColumnNameMaxLength, MinimumLength = 1)] string Name, int Id = 0) : IRequest<ColumnDto?>;

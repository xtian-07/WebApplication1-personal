using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApplication1.Migrations
{
    /// <inheritdoc />
    public partial class UpdateShiftDefaultTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                UPDATE [Shifts]
                SET [StartTime] = '07:00', [EndTime] = '13:00'
                WHERE [ShiftType] = 'Opening'
                  AND [StartTime] = '06:00'
                  AND [EndTime] = '14:00';

                UPDATE [Shifts]
                SET [StartTime] = '13:00', [EndTime] = '19:00'
                WHERE [ShiftType] = 'Mid'
                  AND [StartTime] = '10:00'
                  AND [EndTime] = '18:00';

                UPDATE [Shifts]
                SET [StartTime] = '19:00', [EndTime] = '01:00'
                WHERE [ShiftType] = 'Closing'
                  AND [StartTime] = '14:00'
                  AND [EndTime] = '22:00';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                UPDATE [Shifts]
                SET [StartTime] = '06:00', [EndTime] = '14:00'
                WHERE [ShiftType] = 'Opening'
                  AND [StartTime] = '07:00'
                  AND [EndTime] = '13:00';

                UPDATE [Shifts]
                SET [StartTime] = '10:00', [EndTime] = '18:00'
                WHERE [ShiftType] = 'Mid'
                  AND [StartTime] = '13:00'
                  AND [EndTime] = '19:00';

                UPDATE [Shifts]
                SET [StartTime] = '14:00', [EndTime] = '22:00'
                WHERE [ShiftType] = 'Closing'
                  AND [StartTime] = '19:00'
                  AND [EndTime] = '01:00';");
        }
    }
}

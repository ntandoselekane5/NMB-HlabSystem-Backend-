using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NMB_HlabSystem_Backend_.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceEmDashes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DECLARE @sql nvarchar(max) = N'';
SELECT @sql = @sql + N'UPDATE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name)
    + N' SET ' + QUOTENAME(c.name) + N' = REPLACE(' + QUOTENAME(c.name) + N', NCHAR(8212), N''-'') WHERE '
    + QUOTENAME(c.name) + N' LIKE N''%'' + NCHAR(8212) + N''%'';'
FROM sys.columns c
INNER JOIN sys.tables t ON c.object_id = t.object_id
INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
INNER JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE t.is_ms_shipped = 0
  AND c.is_computed = 0
  AND ty.name IN (N'nvarchar', N'varchar', N'nchar', N'char', N'ntext', N'text');
IF LEN(@sql) > 0 EXEC sp_executesql @sql;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaRenamer.Tracker.Data.Migrations;

/// <inheritdoc />
public partial class AddedByHand : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<int>(
            name: "LibraryRootId",
            table: "Series",
            type: "INTEGER",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "INTEGER");

        migrationBuilder.AlterColumn<string>(
            name: "FolderName",
            table: "Series",
            type: "TEXT",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "TEXT");

        migrationBuilder.AddColumn<bool>(
            name: "AddedByHand",
            table: "Series",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "Kind",
            table: "Series",
            type: "TEXT",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AlterColumn<int>(
            name: "LibraryRootId",
            table: "Movies",
            type: "INTEGER",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "INTEGER");

        migrationBuilder.AlterColumn<string>(
            name: "FolderName",
            table: "Movies",
            type: "TEXT",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "TEXT");

        migrationBuilder.AddColumn<bool>(
            name: "AddedByHand",
            table: "Movies",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        // Scanned shows take the kind of their library folder (TV or anime).
        migrationBuilder.Sql("UPDATE \"Series\" SET \"Kind\" = (SELECT \"Kind\" FROM \"LibraryRoots\" WHERE \"LibraryRoots\".\"Id\" = \"Series\".\"LibraryRootId\");");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AddedByHand",
            table: "Series");

        migrationBuilder.DropColumn(
            name: "Kind",
            table: "Series");

        migrationBuilder.DropColumn(
            name: "AddedByHand",
            table: "Movies");

        migrationBuilder.AlterColumn<int>(
            name: "LibraryRootId",
            table: "Series",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "INTEGER",
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "FolderName",
            table: "Series",
            type: "TEXT",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "TEXT",
            oldNullable: true);

        migrationBuilder.AlterColumn<int>(
            name: "LibraryRootId",
            table: "Movies",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "INTEGER",
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "FolderName",
            table: "Movies",
            type: "TEXT",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "TEXT",
            oldNullable: true);
    }
}

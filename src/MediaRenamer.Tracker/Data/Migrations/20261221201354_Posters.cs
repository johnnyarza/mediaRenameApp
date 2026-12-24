using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaRenamer.Tracker.Data.Migrations;

/// <inheritdoc />
public partial class Posters : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PosterUrl",
            table: "Series",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PosterUrl",
            table: "Movies",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "RefreshedAt",
            table: "Movies",
            type: "TEXT",
            nullable: true);

        // Shows refreshed before posters were kept: refresh them once at the next scan to get the poster.
        migrationBuilder.Sql("UPDATE \"Series\" SET \"RefreshedAt\" = NULL;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PosterUrl",
            table: "Series");

        migrationBuilder.DropColumn(
            name: "PosterUrl",
            table: "Movies");

        migrationBuilder.DropColumn(
            name: "RefreshedAt",
            table: "Movies");
    }
}

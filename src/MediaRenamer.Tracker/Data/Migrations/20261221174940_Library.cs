using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaRenamer.Tracker.Data.Migrations;

/// <inheritdoc />
public partial class Library : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Movies",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                LibraryRootId = table.Column<int>(type: "INTEGER", nullable: false),
                FolderName = table.Column<string>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                Year = table.Column<int>(type: "INTEGER", nullable: true),
                TmdbId = table.Column<int>(type: "INTEGER", nullable: true),
                MatchProblem = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Movies", x => x.Id);
                table.ForeignKey(
                    name: "FK_Movies_LibraryRoots_LibraryRootId",
                    column: x => x.LibraryRootId,
                    principalTable: "LibraryRoots",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Series",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                LibraryRootId = table.Column<int>(type: "INTEGER", nullable: false),
                FolderName = table.Column<string>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                Year = table.Column<int>(type: "INTEGER", nullable: true),
                TmdbId = table.Column<int>(type: "INTEGER", nullable: true),
                MatchProblem = table.Column<string>(type: "TEXT", nullable: true),
                Status = table.Column<string>(type: "TEXT", nullable: true),
                NextAirDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                RefreshedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Series", x => x.Id);
                table.ForeignKey(
                    name: "FK_Series_LibraryRoots_LibraryRootId",
                    column: x => x.LibraryRootId,
                    principalTable: "LibraryRoots",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "MediaFiles",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                LibraryRootId = table.Column<int>(type: "INTEGER", nullable: false),
                RelativePath = table.Column<string>(type: "TEXT", nullable: false),
                Size = table.Column<long>(type: "INTEGER", nullable: false),
                ModifiedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                SeriesId = table.Column<int>(type: "INTEGER", nullable: true),
                MovieId = table.Column<int>(type: "INTEGER", nullable: true),
                ParsedSeason = table.Column<int>(type: "INTEGER", nullable: true),
                ParsedEpisodes = table.Column<string>(type: "TEXT", nullable: true),
                Problem = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MediaFiles", x => x.Id);
                table.ForeignKey(
                    name: "FK_MediaFiles_LibraryRoots_LibraryRootId",
                    column: x => x.LibraryRootId,
                    principalTable: "LibraryRoots",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_MediaFiles_Movies_MovieId",
                    column: x => x.MovieId,
                    principalTable: "Movies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_MediaFiles_Series_SeriesId",
                    column: x => x.SeriesId,
                    principalTable: "Series",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "Seasons",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                SeriesId = table.Column<int>(type: "INTEGER", nullable: false),
                Number = table.Column<int>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Monitored = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Seasons", x => x.Id);
                table.ForeignKey(
                    name: "FK_Seasons_Series_SeriesId",
                    column: x => x.SeriesId,
                    principalTable: "Series",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Episodes",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                SeasonId = table.Column<int>(type: "INTEGER", nullable: false),
                Number = table.Column<int>(type: "INTEGER", nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                AirDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                Monitored = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Episodes", x => x.Id);
                table.ForeignKey(
                    name: "FK_Episodes_Seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalTable: "Seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EpisodeFiles",
            columns: table => new
            {
                EpisodeId = table.Column<int>(type: "INTEGER", nullable: false),
                MediaFileId = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EpisodeFiles", x => new { x.EpisodeId, x.MediaFileId });
                table.ForeignKey(
                    name: "FK_EpisodeFiles_Episodes_EpisodeId",
                    column: x => x.EpisodeId,
                    principalTable: "Episodes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EpisodeFiles_MediaFiles_MediaFileId",
                    column: x => x.MediaFileId,
                    principalTable: "MediaFiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EpisodeFiles_MediaFileId",
            table: "EpisodeFiles",
            column: "MediaFileId");

        migrationBuilder.CreateIndex(
            name: "IX_Episodes_SeasonId_Number",
            table: "Episodes",
            columns: new[] { "SeasonId", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MediaFiles_LibraryRootId_RelativePath",
            table: "MediaFiles",
            columns: new[] { "LibraryRootId", "RelativePath" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MediaFiles_MovieId",
            table: "MediaFiles",
            column: "MovieId");

        migrationBuilder.CreateIndex(
            name: "IX_MediaFiles_SeriesId",
            table: "MediaFiles",
            column: "SeriesId");

        migrationBuilder.CreateIndex(
            name: "IX_Movies_LibraryRootId_FolderName",
            table: "Movies",
            columns: new[] { "LibraryRootId", "FolderName" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Seasons_SeriesId_Number",
            table: "Seasons",
            columns: new[] { "SeriesId", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Series_LibraryRootId_FolderName",
            table: "Series",
            columns: new[] { "LibraryRootId", "FolderName" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Series_TmdbId",
            table: "Series",
            column: "TmdbId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EpisodeFiles");

        migrationBuilder.DropTable(
            name: "Episodes");

        migrationBuilder.DropTable(
            name: "MediaFiles");

        migrationBuilder.DropTable(
            name: "Seasons");

        migrationBuilder.DropTable(
            name: "Movies");

        migrationBuilder.DropTable(
            name: "Series");
    }
}

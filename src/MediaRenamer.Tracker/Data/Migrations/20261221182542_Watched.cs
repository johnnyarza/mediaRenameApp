using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaRenamer.Tracker.Data.Migrations;

/// <inheritdoc />
public partial class Watched : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "JellyfinId",
            table: "Movies",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "PositionTicks",
            table: "Movies",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<bool>(
            name: "WatchPending",
            table: "Movies",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "Watched",
            table: "Movies",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTime>(
            name: "WatchedAt",
            table: "Movies",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "JellyfinId",
            table: "Episodes",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "PositionTicks",
            table: "Episodes",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<bool>(
            name: "WatchPending",
            table: "Episodes",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "Watched",
            table: "Episodes",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTime>(
            name: "WatchedAt",
            table: "Episodes",
            type: "TEXT",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "JellyfinId",
            table: "Movies");

        migrationBuilder.DropColumn(
            name: "PositionTicks",
            table: "Movies");

        migrationBuilder.DropColumn(
            name: "WatchPending",
            table: "Movies");

        migrationBuilder.DropColumn(
            name: "Watched",
            table: "Movies");

        migrationBuilder.DropColumn(
            name: "WatchedAt",
            table: "Movies");

        migrationBuilder.DropColumn(
            name: "JellyfinId",
            table: "Episodes");

        migrationBuilder.DropColumn(
            name: "PositionTicks",
            table: "Episodes");

        migrationBuilder.DropColumn(
            name: "WatchPending",
            table: "Episodes");

        migrationBuilder.DropColumn(
            name: "Watched",
            table: "Episodes");

        migrationBuilder.DropColumn(
            name: "WatchedAt",
            table: "Episodes");
    }
}

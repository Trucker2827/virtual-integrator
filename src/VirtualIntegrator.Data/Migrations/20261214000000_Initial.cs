using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VirtualIntegrator.Data.Migrations;

/// <inheritdoc />
public partial class Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Domains",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                DomainId = table.Column<byte>(type: "smallint", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Domains", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Subnets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DomainId = table.Column<Guid>(type: "uuid", nullable: false),
                SubnetId = table.Column<byte>(type: "smallint", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Subnets", x => x.Id);
                table.ForeignKey(
                    name: "FK_Subnets_Domains_DomainId",
                    column: x => x.DomainId,
                    principalTable: "Domains",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Nodes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SubnetId = table.Column<Guid>(type: "uuid", nullable: false),
                NodeId = table.Column<byte>(type: "smallint", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                NeuronId = table.Column<byte[]>(type: "bytea", nullable: true),
                ProgramId = table.Column<string>(type: "text", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Nodes", x => x.Id);
                table.ForeignKey(
                    name: "FK_Nodes_Subnets_SubnetId",
                    column: x => x.SubnetId,
                    principalTable: "Subnets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "NetworkVariables",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                NodeId = table.Column<Guid>(type: "uuid", nullable: false),
                Index = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                SnvtType = table.Column<string>(type: "text", nullable: true),
                Direction = table.Column<int>(type: "integer", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NetworkVariables", x => x.Id);
                table.ForeignKey(
                    name: "FK_NetworkVariables_Nodes_NodeId",
                    column: x => x.NodeId,
                    principalTable: "Nodes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Bindings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SourceNvId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetNvId = table.Column<Guid>(type: "uuid", nullable: false),
                Service = table.Column<int>(type: "integer", nullable: false),
                Retry = table.Column<byte>(type: "smallint", nullable: false),
                RepeatTimerMs = table.Column<int>(type: "integer", nullable: false),
                TransmitTimerMs = table.Column<int>(type: "integer", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Bindings", x => x.Id);
                table.ForeignKey(
                    name: "FK_Bindings_NetworkVariables_SourceNvId",
                    column: x => x.SourceNvId,
                    principalTable: "NetworkVariables",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Bindings_NetworkVariables_TargetNvId",
                    column: x => x.TargetNvId,
                    principalTable: "NetworkVariables",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Domains_DomainId",
            table: "Domains",
            column: "DomainId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Subnets_DomainId_SubnetId",
            table: "Subnets",
            columns: new[] { "DomainId", "SubnetId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Nodes_SubnetId_NodeId",
            table: "Nodes",
            columns: new[] { "SubnetId", "NodeId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Nodes_NeuronId",
            table: "Nodes",
            column: "NeuronId",
            unique: true,
            filter: "\"NeuronId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_NetworkVariables_NodeId_Index",
            table: "NetworkVariables",
            columns: new[] { "NodeId", "Index" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Bindings_SourceNvId",
            table: "Bindings",
            column: "SourceNvId");

        migrationBuilder.CreateIndex(
            name: "IX_Bindings_TargetNvId",
            table: "Bindings",
            column: "TargetNvId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "Bindings");
        migrationBuilder.DropTable(name: "NetworkVariables");
        migrationBuilder.DropTable(name: "Nodes");
        migrationBuilder.DropTable(name: "Subnets");
        migrationBuilder.DropTable(name: "Domains");
    }
}

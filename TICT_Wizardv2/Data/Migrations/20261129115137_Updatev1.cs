using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TICT_Wizardv2.Data.Migrations
{
    /// <inheritdoc />
    public partial class Updatev1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Knowledgebases_Conversations_ConversationId",
                table: "Knowledgebases");

            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Conversations_ConversationId",
                table: "Projects");

            migrationBuilder.DropIndex(
                name: "IX_Projects_ConversationId",
                table: "Projects");

            migrationBuilder.DropIndex(
                name: "IX_Knowledgebases_ConversationId",
                table: "Knowledgebases");

            migrationBuilder.DropColumn(
                name: "ConversationId",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "ConversationId",
                table: "Knowledgebases");

            migrationBuilder.AddColumn<Guid>(
                name: "KnowledgebaseId",
                table: "Conversations",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                table: "Conversations",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_KnowledgebaseId",
                table: "Conversations",
                column: "KnowledgebaseId");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_ProjectId",
                table: "Conversations",
                column: "ProjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_Conversations_Knowledgebases_KnowledgebaseId",
                table: "Conversations",
                column: "KnowledgebaseId",
                principalTable: "Knowledgebases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Conversations_Projects_ProjectId",
                table: "Conversations",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Conversations_Knowledgebases_KnowledgebaseId",
                table: "Conversations");

            migrationBuilder.DropForeignKey(
                name: "FK_Conversations_Projects_ProjectId",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_KnowledgebaseId",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_ProjectId",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "KnowledgebaseId",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "Conversations");

            migrationBuilder.AddColumn<Guid>(
                name: "ConversationId",
                table: "Projects",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "ConversationId",
                table: "Knowledgebases",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_Projects_ConversationId",
                table: "Projects",
                column: "ConversationId");

            migrationBuilder.CreateIndex(
                name: "IX_Knowledgebases_ConversationId",
                table: "Knowledgebases",
                column: "ConversationId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Knowledgebases_Conversations_ConversationId",
                table: "Knowledgebases",
                column: "ConversationId",
                principalTable: "Conversations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Conversations_ConversationId",
                table: "Projects",
                column: "ConversationId",
                principalTable: "Conversations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}

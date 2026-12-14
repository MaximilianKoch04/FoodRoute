using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Proyecto.Migrations
{
    /// <inheritdoc />
    public partial class SeguridadAuditoriaPedidos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LineaDePedido_Pedido_PedidoId",
                table: "LineaDePedido");

            migrationBuilder.DropForeignKey(
                name: "FK_LineaDePedido_Productos_ProductoId",
                table: "LineaDePedido");

            migrationBuilder.DropForeignKey(
                name: "FK_Pedido_AspNetUsers_VendedorId",
                table: "Pedido");

            migrationBuilder.DropForeignKey(
                name: "FK_Pedido_Clientes_ClienteId",
                table: "Pedido");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Pedido",
                table: "Pedido");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LineaDePedido",
                table: "LineaDePedido");

            migrationBuilder.RenameTable(
                name: "Pedido",
                newName: "Pedidos");

            migrationBuilder.RenameTable(
                name: "LineaDePedido",
                newName: "LineasDePedido");

            migrationBuilder.RenameIndex(
                name: "IX_Pedido_VendedorId",
                table: "Pedidos",
                newName: "IX_Pedidos_VendedorId");

            migrationBuilder.RenameIndex(
                name: "IX_Pedido_ClienteId",
                table: "Pedidos",
                newName: "IX_Pedidos_ClienteId");

            migrationBuilder.RenameColumn(
                name: "ProductoId",
                table: "LineasDePedido",
                newName: "IdProducto");

            migrationBuilder.RenameIndex(
                name: "IX_LineaDePedido_ProductoId",
                table: "LineasDePedido",
                newName: "IX_LineasDePedido_IdProducto");

            migrationBuilder.RenameIndex(
                name: "IX_LineaDePedido_PedidoId",
                table: "LineasDePedido",
                newName: "IX_LineasDePedido_PedidoId");

            // Datos cargados con la versión anterior: se completan los valores nulos
            // antes de que estas columnas pasen a ser obligatorias (NOT NULL).
            migrationBuilder.Sql("UPDATE Productos SET Nombre = CONCAT('Producto ', IdProducto) WHERE Nombre IS NULL OR Nombre = ''");
            migrationBuilder.Sql("UPDATE Productos SET Nombre = LEFT(Nombre, 100) WHERE LEN(Nombre) > 100");
            migrationBuilder.Sql("UPDATE Proveedores SET Nombre = '(sin nombre)' WHERE Nombre IS NULL");
            migrationBuilder.Sql("UPDATE Proveedores SET RazonSocial = '(sin razón social)' WHERE RazonSocial IS NULL");
            migrationBuilder.Sql("UPDATE Proveedores SET Cuit = '00-00000000-0' WHERE Cuit IS NULL");
            migrationBuilder.Sql("UPDATE Lotes SET CodigoLote = CONCAT('LOTE-', IdLote) WHERE CodigoLote IS NULL OR LEN(CodigoLote) > 50");

            migrationBuilder.AlterColumn<string>(
                name: "RazonSocial",
                table: "Proveedores",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Nombre",
                table: "Proveedores",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Cuit",
                table: "Proveedores",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Nombre",
                table: "Productos",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Categoria",
                table: "Productos",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StockMinimo",
                table: "Productos",
                type: "int",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AlterColumn<string>(
                name: "CodigoLote",
                table: "Lotes",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<string>(
                name: "Usuario",
                table: "BajasPorMerma",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaConfirmacion",
                table: "Pedidos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaEntregaReal",
                table: "Pedidos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HojaDeRuta",
                table: "Pedidos",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoCancelacion",
                table: "Pedidos",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Observaciones",
                table: "Pedidos",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Pedidos",
                table: "Pedidos",
                column: "Idpedido");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LineasDePedido",
                table: "LineasDePedido",
                column: "Id");

            migrationBuilder.CreateTable(
                name: "AsignacionesLote",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    LineaDePedidoId = table.Column<int>(type: "int", nullable: false),
                    IdLote = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AsignacionesLote", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AsignacionesLote_LineasDePedido_LineaDePedidoId",
                        column: x => x.LineaDePedidoId,
                        principalTable: "LineasDePedido",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AsignacionesLote_Lotes_IdLote",
                        column: x => x.IdLote,
                        principalTable: "Lotes",
                        principalColumn: "IdLote",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Auditorias",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Usuario = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Accion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Entidad = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntidadId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ValoresAnteriores = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValoresNuevos = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Detalle = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DireccionIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Auditorias", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AsignacionesLote_IdLote",
                table: "AsignacionesLote",
                column: "IdLote");

            migrationBuilder.CreateIndex(
                name: "IX_AsignacionesLote_LineaDePedidoId",
                table: "AsignacionesLote",
                column: "LineaDePedidoId");

            migrationBuilder.CreateIndex(
                name: "IX_Auditorias_Entidad_EntidadId",
                table: "Auditorias",
                columns: new[] { "Entidad", "EntidadId" });

            migrationBuilder.CreateIndex(
                name: "IX_Auditorias_Fecha",
                table: "Auditorias",
                column: "Fecha");

            migrationBuilder.AddForeignKey(
                name: "FK_LineasDePedido_Pedidos_PedidoId",
                table: "LineasDePedido",
                column: "PedidoId",
                principalTable: "Pedidos",
                principalColumn: "Idpedido",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_LineasDePedido_Productos_IdProducto",
                table: "LineasDePedido",
                column: "IdProducto",
                principalTable: "Productos",
                principalColumn: "IdProducto",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Pedidos_AspNetUsers_VendedorId",
                table: "Pedidos",
                column: "VendedorId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Pedidos_Clientes_ClienteId",
                table: "Pedidos",
                column: "ClienteId",
                principalTable: "Clientes",
                principalColumn: "Idcliente",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LineasDePedido_Pedidos_PedidoId",
                table: "LineasDePedido");

            migrationBuilder.DropForeignKey(
                name: "FK_LineasDePedido_Productos_IdProducto",
                table: "LineasDePedido");

            migrationBuilder.DropForeignKey(
                name: "FK_Pedidos_AspNetUsers_VendedorId",
                table: "Pedidos");

            migrationBuilder.DropForeignKey(
                name: "FK_Pedidos_Clientes_ClienteId",
                table: "Pedidos");

            migrationBuilder.DropTable(
                name: "AsignacionesLote");

            migrationBuilder.DropTable(
                name: "Auditorias");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Pedidos",
                table: "Pedidos");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LineasDePedido",
                table: "LineasDePedido");

            migrationBuilder.DropColumn(
                name: "Categoria",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "StockMinimo",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "Usuario",
                table: "BajasPorMerma");

            migrationBuilder.DropColumn(
                name: "FechaConfirmacion",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "FechaEntregaReal",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "HojaDeRuta",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "MotivoCancelacion",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "Observaciones",
                table: "Pedidos");

            migrationBuilder.RenameTable(
                name: "Pedidos",
                newName: "Pedido");

            migrationBuilder.RenameTable(
                name: "LineasDePedido",
                newName: "LineaDePedido");

            migrationBuilder.RenameIndex(
                name: "IX_Pedidos_VendedorId",
                table: "Pedido",
                newName: "IX_Pedido_VendedorId");

            migrationBuilder.RenameIndex(
                name: "IX_Pedidos_ClienteId",
                table: "Pedido",
                newName: "IX_Pedido_ClienteId");

            migrationBuilder.RenameColumn(
                name: "IdProducto",
                table: "LineaDePedido",
                newName: "ProductoId");

            migrationBuilder.RenameIndex(
                name: "IX_LineasDePedido_PedidoId",
                table: "LineaDePedido",
                newName: "IX_LineaDePedido_PedidoId");

            migrationBuilder.RenameIndex(
                name: "IX_LineasDePedido_IdProducto",
                table: "LineaDePedido",
                newName: "IX_LineaDePedido_ProductoId");

            migrationBuilder.AlterColumn<string>(
                name: "RazonSocial",
                table: "Proveedores",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Nombre",
                table: "Proveedores",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Cuit",
                table: "Proveedores",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Nombre",
                table: "Productos",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "CodigoLote",
                table: "Lotes",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Pedido",
                table: "Pedido",
                column: "Idpedido");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LineaDePedido",
                table: "LineaDePedido",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_LineaDePedido_Pedido_PedidoId",
                table: "LineaDePedido",
                column: "PedidoId",
                principalTable: "Pedido",
                principalColumn: "Idpedido",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_LineaDePedido_Productos_ProductoId",
                table: "LineaDePedido",
                column: "ProductoId",
                principalTable: "Productos",
                principalColumn: "IdProducto",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Pedido_AspNetUsers_VendedorId",
                table: "Pedido",
                column: "VendedorId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Pedido_Clientes_ClienteId",
                table: "Pedido",
                column: "ClienteId",
                principalTable: "Clientes",
                principalColumn: "Idcliente",
                onDelete: ReferentialAction.Cascade);
        }
    }
}

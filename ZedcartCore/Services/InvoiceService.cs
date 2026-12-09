
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ZedcartCore.Models;

namespace ZedcartCore.Services
{
    public class InvoiceService
    {
        public byte[] GenerateInvoice(Order order)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    // A4 Page Settings

                    page.Size(PageSizes.A4);

                    page.Margin(35);

                    page.PageColor(Colors.White);

                    page.DefaultTextStyle(x =>
                        x.FontSize(11));


                    // Invoice Header

                    page.Header()
                        .Background("#0b3d91")
                        .Padding(20)
                        .Column(column =>
                        {
                            column.Item()
                                .Text("ZEDCART")
                                .FontSize(30)
                                .Bold()
                                .FontColor("#ffcf00");

                            column.Item()
                                .Text("Your Online Shopping Destination")
                                .FontSize(11)
                                .FontColor(Colors.White);
                        });


                    // Invoice Content

                    page.Content()
                        .PaddingVertical(20)
                        .Column(column =>
                        {
                            column.Spacing(15);


                            // Invoice Title

                            column.Item()
                                .AlignCenter()
                                .Text("ORDER INVOICE")
                                .FontSize(23)
                                .Bold()
                                .FontColor("#0b3d91");


                            // Customer and Invoice Details

                            column.Item().Row(row =>
                            {
                                row.RelativeItem()
                                    .Column(customer =>
                                    {
                                        customer.Spacing(4);

                                        customer.Item()
                                            .Text("BILL TO")
                                            .Bold()
                                            .FontColor("#0b3d91");

                                        customer.Item()
                                            .Text(order.FullName)
                                            .Bold();

                                        customer.Item()
                                            .Text(order.HouseName);

                                        customer.Item()
                                            .Text(order.Street);

                                        if (!string.IsNullOrWhiteSpace(
                                            order.Landmark))
                                        {
                                            customer.Item()
                                                .Text("Landmark: " +
                                                    order.Landmark);
                                        }

                                        customer.Item()
                                            .Text(
                                                order.City + ", " +
                                                order.District);

                                        customer.Item()
                                            .Text(
                                                order.State + " - " +
                                                order.Pincode);

                                        customer.Item()
                                            .Text(
                                                "Phone: " +
                                                order.PhoneNumber);
                                    });


                                row.RelativeItem()
                                    .Column(invoice =>
                                    {
                                        invoice.Spacing(5);

                                        invoice.Item()
                                            .Text("INVOICE DETAILS")
                                            .Bold()
                                            .FontColor("#0b3d91");

                                        invoice.Item()
                                            .Text(
                                                $"Invoice No: ZC-{order.OrderId:D6}");

                                        invoice.Item()
                                            .Text(
                                                $"Order ID: {order.OrderId}");

                                        invoice.Item()
                                            .Text(
                                                "Order Date: " +
                                                order.OrderDate
                                                    .AddHours(5.5)
                                                    .ToString("dd MMM yyyy"));

                                        invoice.Item()
                                            .Text(
                                                "Payment Method: " +
                                                order.PaymentMethod);

                                        invoice.Item()
                                            .Text(
                                                "Payment Status: " +
                                                order.PaymentStatus);

                                        invoice.Item()
                                            .Text(
                                                "Order Status: " +
                                                order.OrderStatus);
                                    });
                            });


                            column.Item()
                                .LineHorizontal(1)
                                .LineColor(Colors.Grey.Lighten2);


                            // Products Table

                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.ConstantColumn(30);

                                    columns.RelativeColumn(4);

                                    columns.RelativeColumn(2);

                                    columns.ConstantColumn(45);

                                    columns.RelativeColumn(2);
                                });


                                // Table Header

                                table.Header(header =>
                                {
                                    header.Cell()
                                        .Element(HeaderCell)
                                        .Text("No.");

                                    header.Cell()
                                        .Element(HeaderCell)
                                        .Text("Product");

                                    header.Cell()
                                        .Element(HeaderCell)
                                        .AlignRight()
                                        .Text("Price");

                                    header.Cell()
                                        .Element(HeaderCell)
                                        .AlignCenter()
                                        .Text("Qty");

                                    header.Cell()
                                        .Element(HeaderCell)
                                        .AlignRight()
                                        .Text("Total");
                                });


                                // Table Data

                                int serialNumber = 1;

                                foreach (var item in order.OrderItems)
                                {
                                    table.Cell()
                                        .Element(BodyCell)
                                        .Text(serialNumber.ToString());

                                    table.Cell()
                                        .Element(BodyCell)
                                        .Text(item.ProductName);

                                    table.Cell()
                                        .Element(BodyCell)
                                        .AlignRight()
                                        .Text(
                                            $"INR {item.Price:N2}");

                                    table.Cell()
                                        .Element(BodyCell)
                                        .AlignCenter()
                                        .Text(item.Quantity.ToString());

                                    table.Cell()
                                        .Element(BodyCell)
                                        .AlignRight()
                                        .Text(
                                            $"INR {item.Subtotal:N2}");

                                    serialNumber++;
                                }
                            });


                            // Order Summary

                            column.Item()
                                .AlignRight()
                                .Width(240)
                                .Column(summary =>
                                {
                                    summary.Spacing(10);

                                    summary.Item().Row(row =>
                                    {
                                        row.RelativeItem()
                                            .Text("Total Items");

                                        row.RelativeItem()
                                            .AlignRight()
                                            .Text(
                                                order.OrderItems
                                                    .Sum(i => i.Quantity)
                                                    .ToString());
                                    });


                                    summary.Item().Row(row =>
                                    {
                                        row.RelativeItem()
                                            .Text("Subtotal");

                                        row.RelativeItem()
                                            .AlignRight()
                                            .Text(
                                                $"INR {order.TotalAmount:N2}");
                                    });


                                    summary.Item().Row(row =>
                                    {
                                        row.RelativeItem()
                                            .Text("Delivery Charge");

                                        row.RelativeItem()
                                            .AlignRight()
                                            .Text("FREE")
                                            .FontColor(Colors.Green.Darken2);
                                    });


                                    // Grand Total

                                    summary.Item()
                                        .Background("#0b3d91")
                                        .Padding(12)
                                        .Row(row =>
                                        {
                                            row.RelativeItem()
                                                .Text("Grand Total")
                                                .Bold()
                                                .FontColor(Colors.White);

                                            row.RelativeItem()
                                                .AlignRight()
                                                .Text(
                                                    $"INR {order.TotalAmount:N2}")
                                                .Bold()
                                                .FontColor(Colors.White);
                                        });
                                });


                            // Payment Information

                            if (order.PaymentStatus == "Pending")
                            {
                                column.Item()
                                    .Background("#fff3cd")
                                    .Padding(10)
                                    .Text(
                                        "Payment Pending - This document is not proof of payment.")
                                    .FontSize(10);
                            }


                            // Thank You Message

                            column.Item()
                                .PaddingTop(15)
                                .AlignCenter()
                                .Text(
                                    "Thank you for shopping with ZEDCART!")
                                .FontSize(14)
                                .Bold()
                                .FontColor("#0b3d91");

                            column.Item()
                                .AlignCenter()
                                .Text(
                                    "This is a computer-generated order document.")
                                .FontSize(9)
                                .FontColor(Colors.Grey.Darken1);
                        });


                    // Page Footer

                    page.Footer()
                        .AlignCenter()
                        .Text(text =>
                        {
                            text.Span("ZEDCART | Page ");

                            text.CurrentPageNumber();

                            text.Span(" of ");

                            text.TotalPages();
                        });
                });
            });


            // Generate PDF as Byte Array

            return document.GeneratePdf();
        }


        // Table Header Design

        private static IContainer HeaderCell(
            IContainer container)
        {
            return container
                .Background("#0b3d91")
                .Padding(8)
                .DefaultTextStyle(x =>
                    x.Bold()
                     .FontColor(Colors.White));
        }


        // Table Body Design

        private static IContainer BodyCell(
            IContainer container)
        {
            return container
                .BorderBottom(1)
                .BorderColor(Colors.Grey.Lighten2)
                .Padding(8);
        }
    }
}

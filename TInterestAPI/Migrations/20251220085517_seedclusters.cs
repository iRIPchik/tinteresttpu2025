using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TInterestAPI.Migrations
{
    /// <inheritdoc />
    public partial class seedclusters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Clusters",
                columns: new[] { "Id", "Code", "Family", "Name" },
                values: new object[,]
                {
                    { 1, "D01", "Leisure", "Активный outdoor" },
                    { 2, "D02", "Leisure", "Активный социальный" },
                    { 3, "D03", "Leisure", "Домашний спокойный" },
                    { 4, "D04", "Leisure", "Домашний интеллектуальный" },
                    { 5, "D05", "Leisure", "Ивенты и впечатления" },
                    { 6, "D06", "Leisure", "Культурный досуг" },
                    { 7, "D07", "Leisure", "Путешествия — эмоции" },
                    { 8, "D08", "Leisure", "Путешествия — исследование" },
                    { 9, "D09", "Leisure", "Социальный досуг" },
                    { 10, "D10", "Leisure", "Гейминг" },
                    { 11, "D11", "Leisure", "Гастро-лайфстайл" },
                    { 12, "D12", "Leisure", "Музыкальный" },
                    { 13, "D13", "Leisure", "Смешанный актив" },
                    { 14, "D14", "Leisure", "Гибкий досуг" },
                    { 15, "C01", "Communication", "Глубокое 1-на-1" },
                    { 16, "C02", "Communication", "Дружеское лёгкое" },
                    { 17, "C03", "Communication", "Лёгкий флирт" },
                    { 18, "C04", "Communication", "Партнёрский настрой" },
                    { 19, "C05", "Communication", "Онлайн-комфорт" },
                    { 20, "C06", "Communication", "Сразу оффлайн" },
                    { 21, "C07", "Communication", "Через совместные занятия" },
                    { 22, "C08", "Communication", "Групповая динамика" },
                    { 23, "C09", "Communication", "Гибкий формат общения" },
                    { 24, "T01", "Topics", "Культура и искусство" },
                    { 25, "T02", "Topics", "Наука и технологии" },
                    { 26, "T03", "Topics", "Саморазвитие и психология" },
                    { 27, "T04", "Topics", "Природа и животные" },
                    { 28, "T05", "Topics", "Спорт и здоровье" },
                    { 29, "T06", "Topics", "Кино и музыка" },
                    { 30, "T07", "Topics", "Гуманитарный микс" },
                    { 31, "T08", "Topics", "Рациональный микс" },
                    { 32, "V01", "Values", "Саморазвитие" },
                    { 33, "V02", "Values", "Семья и друзья" },
                    { 34, "V03", "Values", "Творчество" },
                    { 35, "V04", "Values", "Помощь другим" },
                    { 36, "V05", "Values", "Успех и признание" },
                    { 37, "V06", "Values", "Баланс жизни" },
                    { 38, "V07", "Values", "Самореализация" },
                    { 39, "V08", "Values", "Социальная значимость" },
                    { 40, "V09", "Values", "Гибкие ценности" },
                    { 41, "R01", "Rhythm", "Жаворонок" },
                    { 42, "R02", "Rhythm", "Ночной" },
                    { 43, "R03", "Rhythm", "Планировщик" },
                    { 44, "R04", "Rhythm", "Спонтанный" },
                    { 45, "R05", "Rhythm", "Постоянное обучение" },
                    { 46, "R06", "Rhythm", "Баланс и отдых" },
                    { 47, "R07", "Rhythm", "Спорт-режим" },
                    { 48, "R08", "Rhythm", "Гибкий ритм" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 10);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 11);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 12);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 13);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 14);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 15);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 16);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 17);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 18);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 19);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 20);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 21);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 22);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 23);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 24);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 25);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 26);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 27);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 28);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 29);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 30);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 31);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 32);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 33);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 34);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 35);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 36);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 37);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 38);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 39);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 40);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 41);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 42);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 43);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 44);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 45);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 46);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 47);

            migrationBuilder.DeleteData(
                table: "Clusters",
                keyColumn: "Id",
                keyValue: 48);
        }
    }
}

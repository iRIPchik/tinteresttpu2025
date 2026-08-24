const express = require('express');
const app = express();
const port = 3000;

app.use(express.static(__dirname + '/lb4'));

app.use(express.static(__dirname + '/lb4/bootstrap-5.3.8-dist'));

app.get('/', (req, res) => {
    res.sendFile(__dirname + "/lb4/index.html");
});

app.get('/prod', (req, res) => {
    res.sendFile(__dirname + "/lb4/prod.html");
});

app.get('/about', (req, res) => {
    res.sendFile(__dirname + "/lb4/about.html");
});

app.listen(port, () => {
    console.log(`Сервер успешно запущен на порту ${port}`);
    console.log(`Главная: http://localhost:${port}/`);
});
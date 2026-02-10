# tinteresttpu2025
ИШИТР+ 

## Backend

### Запуск приложения:
**Вариант 1: БЫСТРЫЙ ЗАПУСК**
1. Готовая сборка лежит на гугл диске: https://drive.google.com/drive/folders/1eAUUbp7PyWA0mUqwwVhX-n5LgsuMpe6l?usp=sharing
2. publish → TInterestAPI.exe
3. После запуска открой в браузере: http://localhost:7031/swagger

**Вариант 2: Если нужно править код**
1. TInterestAPI → TInterestAPI.slnx или TInterestAPI → TInterestAPI.csproj (Нужно пробовать и то и то, но лучше открывать через visual studio TInterestAPI.slnx)
2. Дозагрузить необходимые пакеты
3. Запустить проект
4. Если само не открылось, открой в браузере: http://localhost:7031/swagger

**База данных находится на следующем сайте:**
https://supabase.com
Данные для авторизации:
- TinterestOfficial@gmail.com
- fbJ-DME-8U5-tiZ
(В теории можно изменять данные и создавать пользователей через таблицы, но позже сделаю специальную функцию в самом проекте)

---



# Frontend (React)

## Запуск frontend-приложения

1. Перейдите в папку my-react-app:
	```
	cd my-react-app
	```
2. Установите зависимости:
	```
	npm install
	```
3. Запустите приложение в режиме разработки:
	```
	npm start
	```
	Приложение будет доступно по адресу http://localhost:3000

## Доступные команды

В директории проекта можно выполнить:

### `npm start`
Запускает приложение в режиме разработки. Страница автоматически перезагрузится при изменениях в коде. Ошибки линтинга будут отображаться в консоли.

### `npm test`
Запускает тесты в интерактивном режиме. Подробнее о тестировании: https://facebook.github.io/create-react-app/docs/running-tests

### `npm run build`
Создаёт production-сборку приложения в папке `build`. Файлы минифицированы, имена содержат хэши. Приложение готово к деплою.

### `npm run eject`
**Внимание: это необратимая операция!** После выполнения этой команды нельзя будет вернуться назад. Все конфигурационные файлы и зависимости будут скопированы в проект для полного контроля.

## Подробнее

Документация по Create React App: https://facebook.github.io/create-react-app/docs/getting-started

Документация по React: https://reactjs.org/

### Разделение кода
Подробнее: https://facebook.github.io/create-react-app/docs/code-splitting

### Анализ размера сборки
Подробнее: https://facebook.github.io/create-react-app/docs/analyzing-the-bundle-size

### Создание Progressive Web App
Подробнее: https://facebook.github.io/create-react-app/docs/making-a-progressive-web-app

### Расширенная конфигурация
Подробнее: https://facebook.github.io/create-react-app/docs/advanced-configuration

### Деплой
Подробнее: https://facebook.github.io/create-react-app/docs/deployment

### Ошибка минификации при сборке
Подробнее: https://facebook.github.io/create-react-app/docs/troubleshooting#npm-run-build-fails-to-minify

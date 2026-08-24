
const pow = require('./mod1');
const getData = require('./mod2');


let stepen = pow(2, 3); 
console.log('Результат возведения в степень:', stepen); 


getData().then(data => {
    console.log('Данные, полученные через модуль:', data);
});
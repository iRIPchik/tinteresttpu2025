// 1 задание на функции 
// Написать функцию которая принимает 2 аргумента число и его степень, функция 
// возводит число в степень, согласно переданного аргумента и показывает остаток деления 
// на 2.  

function task1(x, y) {
  return (x ** y) % 2;
}
console.log(task1(5, 2));
// 2 задание на функции 
// Написать функцию, которой принимает в качестве параметров аргументов, имя, 
// фамилия и возраст. Функция должна передавать данные в внешний объект, вызов метода 
// объекта выводит в консоли результат "Привет Иван Иванов, возрастом 17 лет 

function task2(name, lastname, age) {
  person.name = name;
  person.lastname = lastname;
  person.age = age;
}
let person = {
  name: "",
  lastname: "",
  age: "",
  showin() {
    console.log(`Привет ${this.name} ${this.lastname}, возрастом ${this.age} лет`)
  }
}
task2("Иван", "Иванов", 17);
person.showin();

// 3 задание на функции 
//         Сделайте функцию, которая принимает параметром число от 1 до 7, а возвращает день 
// недели на русском языке. Подсказка можно использовать конструкцию switch. 

function week(x) {
  switch (x) {
    case 1:
      return "Понедельник";
    case 2:
      return "Вторник";
    case 3:
      return "Среда";
    case 4:
      return "Четверг";
    case 5:
      return "Пятница";
    case 6:
      return "Суббота";
    case 7:
      return "Воскресенье";
    default:
      return "Некорректный номер";
  }
}
console.log(week(2));

// У нас есть объект, в котором хранятся зарплаты, напишите функцию, которая 
// суммирует все зарплаты и выволит отдельно в переменную и в консоль,  
// можно используя цикл, можно без цикла. 

let result = {
  salary: [
    {
      name: "ivan",
      salary: 122000,
      department: "web",
    },
    {
      name: "Semen",
      salary: 130000,
      department: "backend",
    },
    {
      name: "Alena",
      salary: 110000,
      department: "seo",
    },
    {
      name: "Vera",
      salary: 140000,
      department: "devops",
    },
  ],
};
let res = 0;
for (let i = 0; i < result.salary.length; i++) {
  res += result.salary[i].salary;
}
console.log(res);

// Необходимо из объекта, который лежит в константе post вывести значения, к 
// которым приписан комментарий, в консоль. 
"use strict";

const post = {
  author: "John", // вывести этот текст 
  postId: 23,
  comments: [
    {
      userId: 10,
      userName: "Alex",
      text: "lorem ipsum",
      rating: {
        likes: 10,
        dislikes: 2, // вывести это число 
      },
    },
    {
      userId: 5, // вывести это число 
      userName: "Jane",
      text: "lorem ipsum 2", // вывести этот текст 
      rating: {
        likes: 3,
        dislikes: 1,
      },
    },
  ],
};
console.log(`${post.author} ${post.comments[0].rating.dislikes} ${post.comments[1].userId} ${post.comments[1].text}`);

//   Необходимо написать функцию, которая меняет данные в объекте post, в зависимости 
// от принимаемого параметра.  

"use strict";

const post1 = {
  author: "John",
  postId: 23, //  в аргумент postId передаем параметр и меняем значение  
  comments: [
    {
      userId: 10,
      userName: "Alex",
      text: "lorem ipsum",
      rating: {
        likes: 10, // в аргумент likes передаем значение  
        dislikes: 2,
      },
    },
    {
      userId: 5,
      userName: "Jane", //  заменить имя 
      text: "lorem ipsum 2",
      rating: {
        likes: 3,
        dislikes: 1,
      },
    },
  ],
}; 

function rep(x, y, id=0) {
  switch (x) {
    case "postId": post1.postId = y;
    break;
    case "likes":
      for (let i = 0; i < post1.comments.length; i++) {
        if (post1.comments[i].userId == id) post1.comments[i].rating.likes = y;
      }
      break;
    case "userName":
      for (let i = 0; i < post1.comments.length; i++) {
        if (post1.comments[i].userId == id) post1.comments[i].userName = y;
      }
      break;
    default: console.log("Неверное значение");
    break;
  }
}

rep("postId", 50);
rep("likes", 100, 10);
rep("userName","Lora",5);

console.log(post1);

// 1 Используя функцию конструктор, создать объект принимающий 3 аргумента (год, 
// названием марки машины, цена). Созданному объекту определить метод с названием  
// getprice,  который выводит  в консоль стоимость машины. 

function Car(year, brand, price) {
  this.year = year;
  this.brand = brand;
  this.price = price;

  this.getprice = function () {
    console.log(this.price);
  };
}

let car1 = new Car(2020, "Toyota", 2500000);
car1.getprice();

// 2 
// Используя функцию конструктор создать объект, который принимает в 
// переменную массив чисел. В качестве метода объекта написать функцию с названием 
// getsum , которая считает сумму элементов массива (например можно использовать цикл for 
// для перебора элементов массив и переменную, куда можно складывать результат). При 
// вывозе метода объекта object.getsum() -  получаем в консоли сумму элементов массива  

function Numb(x){
  this.num=x;
  this.getsum=function(){
    let res=0;
    for(let i=0; i<this.num.length;i++){
      res+=this.num[i];
    }
    console.log(res);
  }
}
let object = new Numb([1, 2, 3, 4, 5]);
object.getsum();
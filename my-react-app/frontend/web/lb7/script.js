// Дан массив products, необходимо цену каждого продукта уменьшить на 15% используя 
// метод forEach. 
const products = [ 
{ 
id: 3, 
price: 200, 
}, 
{ 
id: 4, 
price: 900, 
}
]
let res=0;
products.forEach((item)=>{
  res+=item.price;
});
console.log(res);

// Необходимо вывести в консоль массив продуктов в котором есть хоть одна 
// фотография используя метод filter. Исходные данные - массив products. 
const products1 = [ 
{ 
id: 3, 
price: 127, 
photos: [ 
"1.jpg", 
"2.jpg", 
], 
}, 
{ 
id: 5, 
price: 499, 
photos: [], 
}, 
{ 
id: 10, 
price: 26, 
photos: [ 
"3.jpg", 
], 
}, 
{ 
id: 8, 
price: 78, 
}, 
]; 

let result = products1.filter((item) => item.photos && item.photos.length>0); 
console.log(result);

// C помощью функции конструктора создать 2 объекта описывающих человека 
// рост, вес. возрат. Объекты должны иметь 2 метода при запуске которых 1 метод выводит в 
// консоль сообщение челок идет. Второй метод должен выводить в консоль человек сидит.   
// Методы необходимо добавить в объекты с помощью свойства prototype. Так же необходимо 
// в объекты добавить свойста – год рождения.
function people(h,w,a,b){
  this.height=h;
  this.weight=w;
  this.age=a;
  this.birthYear = b;
}
people.prototype.walk=function(){
    console.log("Человек идет");
  };
people.prototype.sit=function(){
    console.log("Человек сидит");
  };
const people1 = new people(175, 70, 25, 2001);
const people2 = new people(185, 85, 32, 1994);
console.log(people1);
console.log(people2);
people1.walk();
people1.sit();

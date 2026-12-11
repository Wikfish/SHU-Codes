#include<iostream>
using namespace std;
#pragma once
class father
{
public:
	int age;
	father()
	{
		cout << "father的构造函数" << endl;
	}
	~father()
	{
		cout << "father的析构函数" << endl;
	}
//父类的构造函数先进行，析构函数后进行
protected:
	int card;
private:
	int money;
};
class father2
{
public:
	int age;
};
//公共继承，继承后的对象权限不改变，不可访问父类的私有对象
class son1 :public father,public father2
//多继承，一般不使用这种写法
{
public:
	int age;
	int toy;
	son1()
	{
		cout << "子类的构造函数" << endl;
	}
	~son1()
	{
		cout << "子类的析构函数" << endl;
	}
	void show()
	{
		cout << age << endl;
		cout << card << endl;
		//cout << money << endl;
		//报错：成员 "father::money" (已声明 所在行数:11，所属文件:"D:\C语言代码\VS2022代码\类——继承\标头.h") 不可访问
	}
};
//保护继承，继承后公共对象和保护对象都变成保护对象，不可访问父类的私有对象
//私有继承，变成私有对象，不可访问私有对象

//虚基类继承解决菱形继承问题
class animal
{
public:
	int a_age;
};
//class human :public animal {};
//class fish :public animal {};
//class fishman :public fish, public human {};
//这种BC继承A，D继承BC的继承称为菱形继承（也叫钻石继承）
//这种继承，D会继承到B继承的A的a_age和C继承的的A的a_age，就会有指代不明的问题

//写成下面这样就可以把从BC继承的A合成为同一个对象
class human :virtual public animal 
{
public:
	int length;
};
class fish :virtual public animal 
{
public:
	int height;
};
class fishman :public fish, public human {};
//虚拟继承实际上是创建一个指针vbptr指向A中的对象，D继承BC的时候也继承了他们各自的指针，而这两个指针指向同一个a_age
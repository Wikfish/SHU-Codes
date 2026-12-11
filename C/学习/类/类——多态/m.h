#include<iostream>
using namespace std;
#pragma once 
class animal
{
public:
	//virtual前缀表示这是一个虚函数，运行时利用动态多态，动态多态在运行的时候才绑定地址
	//这样创建的虚函数会同时在这个类下面创建一个vfptr指针，指向一块vftable空间，里面存放了虚函数的地址
	virtual void speak()
	{
		cout << "动物叫" << endl;
	}
};
class cat :public animal
{
public:
	//成员继承父类虚函数的时候可以不加virtual，主要是提醒程序员这是一个虚函数的重写
	//返回类型，函数名，参数列表和父类中的虚函数相同，那么此时会发生虚函数的重写，不然就是一个新的函数
	//cat也继承了vfptr，在重写的时候，cat自己的vfptr会指向自己的speak函数
	virtual void speak() override
	//override表示这个函数在对一个父类的虚函数进行重写
	//它还可以提醒程序员拼写错误，如果没加override，这个函数依然可以重写父类的虚函数，但假如程序员拼错了函数名，或者函数签名写错了，override会报错
	//对非虚函数的重写加上override会报错
	{
		cout << "喵喵喵" << endl;
	}
};
class dog :public animal
{
public:
	virtual void speak() override
	{
		cout << "汪汪汪" << endl;
	}
};
void test(animal& animal)
//父类的引用可以接受子类的对象，例如这里可以传入cat，dog类的对象
{
	animal.speak();
	//如果speak不是一个虚函数，无论传入的是cat还是dog，调用的speak都是animal的speak
}


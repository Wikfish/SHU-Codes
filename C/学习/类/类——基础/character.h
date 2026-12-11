#ifndef CHARACTER_H
#define CHARACTER_H
//这一串可以防止重复包含头文件
#include<string>
#include<iostream>
#pragma once
//现代cpp的特性，头文件加上这一串，也 可以防止重复包含头文件
using namespace std;
class player
{
public:
	string name;
	int level;
	double damage;
};
class monster
{
public:
	string name;
	int level;
	double defence;
	
private:
	int money;
public:
	void set_money(int a);
	int get_money();
};
class world
{
public:
	monster m;
	player p;
	static string weather;
	int year;
	//创建一个静态的成员，这个成员是这个类的所有对象共享的
	//要使用他需要在cpp文件里面事先初始化
	static void show_weather()
	{
		cout << weather << endl;
		//year = 10;
		//报错：非静态成员引用必须与特定对象相对
	}
	//静态成员函数只可以访问静态成员
	//因为这个函数是所有对象共享的，如果访问了非静态的成员，会不清楚这个成员是谁的
};
//类可以作为另一个类的成员，这样写的时候，作为成员的类先进行构造，后析构
/*
类的存储
1、类的成员变量和成员函数是分开存储的，成员变量存储在类里面，函数存储在其他地方，编译器有一种方式知道这个函数是哪个对象在调用
2、静态的成员和函数存储在类外
3、空的类大小是1byte，有成员的类大小和他成员的大小相关
*/


void fight(player p, monster m);
#endif //CHARACTER_H

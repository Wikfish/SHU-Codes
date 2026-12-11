#include<iostream>
#pragma once
using namespace std;
class health
{
public:
	int temp_h;
	int perm_h;
	int* still_h;
	health(int a, int b, int* c = NULL) :temp_h(a), perm_h(b), still_h(c) {};
//（1）利用成员函数(必须)实现前置++
	health & operator++()
	{
		++temp_h, ++perm_h;
		return *this;
		//返回本身实现链式调用（也就是++(++a)）
	}
//（2）利用成员函数(必须)实现后置++
	health operator++(int)
		//这个int是占位参数，用来和前置++区分
	{
		health temp(*this);
		temp_h++, perm_h++;
		return temp;
		//返回临时的类，以实现先输出再++
	}
//（6）实现赋值运算符的重载
	health& operator=(const health &x)
	{
		perm_h = x.perm_h;
		temp_h = x.temp_h;
		if (still_h != NULL)
		{
			delete still_h;
			still_h = NULL;
		}
		if (x.still_h != NULL)
		{
			still_h = new  int(*x.still_h);
		}
		//防止传入的指针为空指针
		return *this;	
	}
//（7）实现()的重载#仿函数
	void operator()()
	{
		cout << "该角色的总生命值 = " << perm_h + temp_h << endl;
	}
};
//（3）全局函数实现+运算符的重载
health operator+(health& x,health& y)
{
	health temp(0,0);
	temp.perm_h = x.perm_h + y.perm_h;
	temp.temp_h = x.temp_h + y.temp_h;
	return temp;
}
//（4）全局函数（必须）实现<<运算符的重载
ostream & operator<<(ostream& cout,const  health& x)
	//cout是一个独一无二的ostream类型的对象，必须以引用方式传入
	//要让cout像<<a<<b<<endl这样链式调用，要返回他本身的引用
	//传入的值需要const修饰，因为在后置++重载中返回的值是一个是一个临时变量，不能被普通引用接受
{
	cout << " 永久：" << x.perm_h << " 临时：" << x.temp_h;
	return cout;
}
//（5）全局函数实现关系运算符重载
bool operator==(const health& a, const health& b)
{
	if (a.perm_h == b.perm_h && a.temp_h == b.temp_h)
		return true;
	else
		return false;
}
bool operator!=(const health& a, const health& b)
{
	if (a.perm_h == b.perm_h && a.temp_h == b.temp_h)
		return false;
	else
		return true;
}
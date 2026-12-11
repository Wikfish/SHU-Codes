#include<iostream>
using namespace std;
int f1(int a, int b = 1, int c = 2)
{
	return a + b + c;
}
//函数的默认值，若第x个参数有默认值，则他后面的所有参数都要有默认值
int f2(int a, int)
{
	return a;
}
//函数的占位参数，调用这个函数的时候，占位参数也需要值
/*
函数重载：
1、同一作用域
2、函数名相同
3、函数类型、个数、顺序至少有一个不同
4、函数返回值不一样不能作为条件
之前的new_swap交换函数中便写了一个利用了函数重载的模板函数，一个用于处理int、double之类的类型，另一个处理数组
*/
void c(int a)
{
	int c = 1;
}
void c(double a)
{
	int c = 1;
}
//个数不一样
void c(int a,char b)
{
	int c = 1;
}
void c(char b,int a)
{
	int c = 1;
}
//顺序不一样
//易错点一、
void c(int &a)
{
	int c = 1;
}
void c(const int &a)
{
	int c = 1;
}
//这两个函数也可以触发函数重载，因为前一个函数只能接受非常量左值
//易错点二、
void c(float a,float b = 2)
{
	int c = 1;
}
void c(float a)
{
	int c = 1;
}
//带有默认参数的时候，重载函数很可能错误，不建议给重载函数加上默认参数
int main()
{
	int x = f1(1);
	cout << "x=" << x << endl;
	int y = f1(9, 9, 9);
	cout << "y=" << y << endl;
	return 0;
}
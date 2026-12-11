#ifndef CLASS_H
#define CLASS_H
#endif // !CLASS_H

#include<iostream>
using namespace std;
#pragma once

class test
{
public:
	int age;
	int* weight;
	test()
	{
		cout << "无参（默认）构造启动" << endl;
	}
	//不写构造函数的话，编译器会写个函数体为空的无参构造函数
	test(int baka,int *c):age(baka),weight(c)
	//初始化列表，相当于在函数体里面写了age = baka;
	{
		cout << "有参构造启动" << endl;
	}
	//一般用于初始化
	test(const test &p)
	{
		age = p.age;
		weight = new int(*p.weight);
		//深拷贝用于拷贝堆区的数据
		//编译器默认提供的拷贝是浅拷贝，即weight = p.weight;只传递值，忽略了这样new
		//出来的堆区成员指向的地址和传进来的堆区成员指向的地址相同，导致最后释放
		//堆区数据的时候重复释放同一个地址的数据导致崩溃
		cout << "拷贝构造启动" << endl;
	}
	//拷贝构造可以把另一个类的数据传给将要构造的类
	//以值的形式把类传入函数，是将传入的类拷贝给函数内新建的类
	//return返回的类也是这样
	~test()
	{
		delete weight;
		cout << "析构启动" << endl;
	}
	//析构函数会在类被销毁的时候启动，一般用于释放堆内的空间

/*
编译器提供构造函数的三种情况
1、程序员什么都没写，编译器提供空的无参，有参，以及传所有值的拷贝
2、程序员写了有参，编译器只提供拷贝
3、程序员写了拷贝，编译器什么都不提供
因此写了更后面的构造函数，要把前面的也写上

*/
};

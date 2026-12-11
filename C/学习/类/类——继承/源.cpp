#include"标头.h"
#include<iostream>
using namespace std;
int main()
{
	son1 k;
	k.age = 100;
	k.father::age = 200;
	k.father2::age = 300;
	cout << k.age << "&" << k.father::age << "&" << k.father2::age << endl;
	//对于子类和父类重名的成员，子类要访问的话，需要加上 father:: 表示作用域是父类
	// 一个子类可以继承多个父类，只需要用作用域 father:: 区分就行了
	//函数和静态成员也一样
	cout << "————————————————————" << endl;
//菱形继承部分
	fishman m;
	m.a_age = 18;
	cout << m.fish::a_age << m.human::a_age << m.a_age << endl;
	//打印三个18，这三个都是同一个
	return 0;
}
#include"class.h"
#include<iostream>
using namespace std;
int main()
{
	test a;//这个时候调用默认构造函数，不能带括号却不传值
	a.age = 18;
	test b = test(a);//也可以写成test b(a);
	test c(10);
	test(10);//匿名对象，执行完之后立刻销毁
	//test(a);用拷贝函数做的匿名对象会报错
	cout <<"c的年龄" << c.age << endl;

	return 0;
}
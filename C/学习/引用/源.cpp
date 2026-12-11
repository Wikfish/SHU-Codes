#include<iostream>
using namespace std;
void func(int& a)
{
	a++;
}
//引用作为函数的参数，可以达到类似于指针的效果，将形参的改变反映到实参上
int *func2(int& a)
{
	a++;
	return &a;
}
//局部变量的地址，或引用不能作为返回值，这样返回的值使用一次后便会变成乱码、
int& func3()
{
	static int a = 1;
	return a;
}
//将函数中声明的变量改为静态变量之类的变量就可以返回出去了
int main()
{
	int c = 1;
	func(c);
	cout << c << endl;
	int &b = func3();
	cout << "b = " << b << endl;
	func3() = 1000;
	cout << "b = " << b << endl;
	//func3()这样返回非局部变量的引用函数可以作为赋值运算符的左值
	cout << "func3() = " << func3() << endl;
	//这里func3()就相当于函数中a这个变量的引用，只是这个变量本身不能使用了
	return 0;
}
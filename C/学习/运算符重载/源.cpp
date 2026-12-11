#include"标头.h"
#include<iostream>
using namespace std;
int main()
{
	health jerry(10, 20);
	health tom(20, 30);
	health bob(0, 0);
	bob = operator+(jerry, tom);
	//bob = jerry + tom;
	//也可以简写成这样

	cout << ++bob << endl;
	cout << bob++ << endl;
	cout << bob << endl;
	//int ttt = bob == jerry;
	cout << (bob == jerry) << (bob != jerry) << endl;
	//<<运算符优先级高于==，所以要加括号
	//利用左移运算符重载简化代码
	bob();
	jerry();
	return 0;
}
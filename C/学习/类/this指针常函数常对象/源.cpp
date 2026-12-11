#include<iostream>
using namespace std;
class person
{
public:
	int age;
	mutable int id;
	void test1(int age)
	{
		this->age = age;
		//this指针是用来判断这个成员函数是哪个对象在调用，this指向那个对象的地址
		//在这种形参名和类成员名相同的情况，用this指针可以区分形参和类成员
		//this指针实际上是一个指针常量，指向不可修改
	}
	void test2(int age) const
	//const修饰的成员函数称作常函数，相当于在this指针前面加了个const 使其变成常量指针常量
	{
		//this->age = age;
		//这句话会报错：表达式必须是可修改的左值
		this->id = 55;
		//被mutable修饰的成员不受const影响
	}
};
int main()
{
	person tom;
	tom.age = 99;
	cout << tom.age << endl;
	tom.test2(10);
	cout << tom.age << endl;
	const person jerry;
	//定义一个常对象
	//jerry.age = 10;
	// 常对象不能直接修改值
	//jerry.test2;
	//常对象只可以调用常函数，防止成员被普通函数修改
	jerry.id = 1;
	//加了mutable的成员可以在常对象中修改
	return 0;
}
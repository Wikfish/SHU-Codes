#include<iostream>
#include<exception>//有时候没有包含他也可以使用其中内容，可能是其他的库包含了他
#include"error.h"
int main()
{
	
	Log::SetLogLevel(LogLevel::DEBUG);
	//定义LogLevel
	double num1 = 10;
	double num2 = 0;
	std::cin >> num2;
	try
	{
		if (num2 == 0)
		{
			throw std::invalid_argument("除数不能为0");
		}
		if (num2 < 0)
		{ 
			throw std::invalid_argument("我不会算负数");//抛出异常的时候，实际上是创建了一个invalid_argument类并用括号里的字符串对其初始化
		}
		if (num2 > 100)
		{
			throw"除数太大了";
		}
		std::cout << "如果捕获了invalid_argument你是看不到这个的" << std::endl;//抛出异常后，会直接跳到捕获的代码，后面的代码就不会执行了，有点类似switch和case
	}
	catch(const std::invalid_argument& e)//捕获invalid_argument异常并把异常类常引用给e，必须加const修饰，因为异常是只读的，不需要任何修改也不能修改
	{
		SL(LogLevel::ERROR,e.what());
		return 0;
	}
	catch (const char* e)//捕捉字符串异常，也就是捕获抛出的字符串
	{
		SL(LogLevel::ERROR,e);
		return 0;
	}
	catch (const std::exception&)
	{
		std::cout << "未知错误" << std::endl;
	}
	return 0;
}
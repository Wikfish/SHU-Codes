#include<chrono>//主要库之一
#include<iostream>
#include<iomanip>
int main()
{
	auto clockSystem = std::chrono::system_clock::now();//获取当前时间点，同时定义一个时钟系统，以进行对时间的各种操作，对时间的输出，计算，等等都是基于
	std::time_t duration = std::chrono::system_clock::to_time_t(clockSystem); //获取一个时间跨度，1970年1月1日到现在的秒数，用于进一步加工成可读的时间
	std::tm localTime;
	localtime_s(&localTime, &duration);
	auto since_epoch = clockSystem.time_since_epoch();
	auto millis = std::chrono::duration_cast<std::chrono::milliseconds>(
		since_epoch) % 1000;
	std::cout << std::put_time(&localTime, "%Y-%m-%d %H:%M:%S");//输出年月日时分秒部分
	std::cout<< "." << std::setfill('0') << std::setw(3) << millis.count() << std::endl;//输出毫秒部分
	/*
	setw(3)表示输出的一定是3位，setfill('0')表示不足3位的部分填充0
	例如： 都有 只有setw 只有setfill
	123    123  123      123
	023    023   23      23
	001    001    1      1
	*/
	
	return 0;
}
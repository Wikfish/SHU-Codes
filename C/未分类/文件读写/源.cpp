#include<fstream>
#include<iostream>
int main() {
	std::ofstream outFile("test.txt");
	if (!outFile) {
		std::cerr << "无法打开文件" << std::endl;
	}
	outFile << "这是第一行\n";
	outFile << "test test\n";
	return 0;
}
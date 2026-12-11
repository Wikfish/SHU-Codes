#include<iostream>
#include"BST.hpp"
int main() {
	BST tree;
	Node* p;
	START:
	int choice, nums, temp;
	int times = 0;
	std::cout << "请输入序号：" << std::endl;
	std::cout << "1、生成新树" << std::endl;
	std::cout << "2、添加结点" << std::endl;
	std::cout << "3、查找结点" << std::endl;
	std::cout << "4、删除结点" << std::endl;
	std::cout << "5、显示树" << std::endl;
	std::cout << "6、退出" << std::endl;
	std::cin >> choice;
	std::cout << "进行操作：" << choice << std::endl;
	switch (choice) {
	case 1:
		if (!tree.IsEmpty()) {
			std::cout << "树非空，请先删除树" << std::endl;
			break;
		}
		std::cout << "请输入结点数量n：";
		std::cin >> nums;
		std::cout << "请输入" << nums << "个数，用空格分隔，输入完毕后按回车" << std::endl;
		//10 个实例整数
		//7 14 3 19 8 2 16 11 5 20
		for (int i = 0; i < nums; i++) {
			std::cin >> temp;
			if (tree.AddNode(temp)) {
				times++;
			}
		}
		std::cout << "成功添加" << nums << "个结点中的" << times << "个结点" << std::endl;
		break;
	case 2:
		std::cout << "请输入结点值：";
		std::cin >> temp;
		if (tree.AddNode(temp))
			std::cout << "添加成功" << std::endl;
		else
			std::cout << "添加失败，结点已存在" << std::endl;
		break;
	case 3:
		std::cout << "请输入结点值：";
		std::cin >> temp;
		p = tree.FindNode(temp);
		if (p == nullptr)
			std::cout << "查找失败，结点不存在" << std::endl;
		else
			std::cout << "查找成功" << std::endl;
		break;
	case 4:
		std::cout << "请输入结点值：";
		std::cin >> temp;
		if (tree.RemoveNode(temp))
			std::cout << "删除成功" << std::endl;
		else
			std::cout << "删除失败，结点不存在或发生意外" << std::endl;
		break;
		break;
	case 5:
		tree.ShowTree();
		break;
	case 6:
		goto END;
	default:
		std::cout << "无效序号，请重新输入" << std::endl;
	}
	goto START;
	END:
	return 0;
}
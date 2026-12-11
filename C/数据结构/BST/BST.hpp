#pragma once
#include<stack>
struct Node{
	double value = 0;
	Node* left = nullptr;
	Node* right = nullptr;
	int height = 1;
	bool operator<(const Node& other) const {
		return value < other.value;
	}
	bool IsBalance() {
		int lh = 0, rh = 0;
		if (left != nullptr)
			lh = left->height;
		if (right != nullptr)
			rh = right->height;
		int t = lh - rh;	//◊Û”“∏ﬂ∂»≤Ó÷µ
		if (t < 0)t = -t;
		if (t > 1)return false;
		return true;
	}
	void UpdateHeight() {
		int lh = 0, rh = 0;
		if (left != nullptr)
			lh = left->height;
		if (right != nullptr)
			rh = right->height;

		if (lh > rh)
			height = lh + 1;
		else 
			height = rh + 1;
	}
};

class BST {
public:
	BST();
	~BST();
	bool AddNode(double v);
	bool RemoveNode(double v);
	Node* FindNode(double v);
	bool ShowTree();
	bool IsEmpty();
protected:
	Node* root = nullptr;

	void NewTree();
private:

	

	Node* CheckBalance(std::stack<Node*>& path, std::stack<int>& direction);
	Node* ReBalance(Node* target);
	void LF(Node* father, Node* son);
	void RF(Node* father, Node* son);
};
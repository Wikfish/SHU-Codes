#include<iostream>
#include<stack>
#include<queue>
#include"BST.hpp"
BST::BST() {}
BST::~BST() {
	if (root == nullptr)return;
	Node* fp = root;
	std::queue<Node*> q;
	q.push(fp);
	while (!q.empty()) {
		fp = q.front();
		q.pop();
		if (fp->left != nullptr)
			q.push(fp->left);
		if (fp->right != nullptr)
			q.push(fp->right);
		delete fp;
	}
}
//生成新的树
void BST::NewTree() {
	root = nullptr;
}
//添加结点
//成功返回true，结点已存在返回false
bool BST::AddNode(double v) {
	if (root == nullptr) {	//判断树是否为空
		Node* np = new Node{ v };
		root = np;
		return true;
	}
	Node* fp = root;	//检索指针
	std::stack<Node*> path;	//回溯路径
	std::stack<int> direction;	//回溯方向，用于更新平衡后结点连接
	//加入新节点
	while (true) {
		if (v < fp->value) {	//检查左
			if (fp->left != nullptr) {
				path.push(fp);	//路径入栈
				direction.push(0);
				fp = fp->left;
			}
			else {
				path.push(fp);	//路径入栈
				direction.push(0);
				Node* np = new Node{ v };	//新节点
				fp->left = np;
				break;
			}
		}
		else if (v > fp->value) {	//检查右
			if (fp->right != nullptr) {
				path.push(fp);	//路径入栈
				direction.push(1);
				fp = fp->right;
			}
			else {
				path.push(fp);	//路径入栈
				direction.push(1);
				Node* np = new Node{ v };
				fp->right = np;
				break;
			}
		}
		else {
			return false;//已存在目标结点
		}
	}
	if (!direction.empty()) direction.pop();//删除多余的一个来路
	//更新高度，检测平衡
	Node* newRoot = CheckBalance(path, direction);
	if (newRoot == nullptr)return false;
	root = newRoot;
	return true;	
}
//检查平衡函数
Node* BST::CheckBalance(std::stack<Node*>& path, std::stack<int>& direction) {
	//path数量会比direction多1，因为根没有来时方向
	Node* fp = nullptr;
	Node* father;
	int dir;
	while (!path.empty()) {
		fp = path.top();
		path.pop();
		fp->UpdateHeight();
		if (fp->IsBalance()) {
			if (!direction.empty())direction.pop();
			continue;//平衡则下一次循环
		}

		fp = ReBalance(fp);//平衡后根
		if (direction.empty()) {
			return fp;
		}
		else {
			dir = direction.top();
			direction.pop();
			father = path.top();
			if (dir) {
				father->right = fp;
			}
			else {
				father->left = fp;
			}
		}
	}
	return fp;
}
//重平衡函数
Node* BST::ReBalance(Node* tp) {
	Node* nodes[3];//记录三个可能旋转的结点
	nodes[0] = tp;
	int type[2] = { 0 };//记录旋转类型
	Node* fp = tp;
	int i = 0;
	for (i = 0; i < 2; i++) {
		int lh = 0, rh = 0;
		if (fp->left != nullptr)
			lh = fp->left->height;
		if (fp->right != nullptr)
			rh = fp->right->height;
		if (lh > rh) {//L
			type[i] = 0;
			fp = fp->left;
			nodes[i + 1] = fp;
		}
		else if(rh > lh){//R
			type[i] = 1;
			fp = fp->right;
			nodes[i + 1] = fp;
		}
		else {
			type[i] = (i == 0) ? 0 : type[0];
			break;
		}
	}
	//进行旋转
	if (type[0])
		if (type[1]) {
			//RR
			LF(nodes[0], nodes[1]);
			nodes[0]->UpdateHeight();
			nodes[1]->UpdateHeight();
			return nodes[1];
		}
		else {
			//RL
			RF(nodes[1], nodes[2]);
			LF(nodes[0], nodes[2]);
			nodes[0]->UpdateHeight();
			nodes[1]->UpdateHeight();
			nodes[2]->UpdateHeight();
			return nodes[2];
		}
	else
		if (type[1]) {
			//LR
			LF(nodes[1], nodes[2]);
			RF(nodes[0], nodes[2]);
			nodes[0]->UpdateHeight();
			nodes[1]->UpdateHeight();
			nodes[2]->UpdateHeight();
			return nodes[2];
		}
		else {
			//LL
			RF(nodes[0], nodes[1]);
			nodes[0]->UpdateHeight();
			nodes[1]->UpdateHeight();
			return nodes[1];
		}
}
//左旋转
void BST::LF(Node* father, Node* son) {
	if (son->left != nullptr)
		father->right = son->left;
	else
		father->right = nullptr;
	son->left = father;
}
//右旋转
void BST::RF(Node* father, Node* son) {
	if (son->right != nullptr)
		father->left = son->right;
	else
		father->left = nullptr;
	son->right = father;
}
//删除结点
//成功返回true，结点不存在返回false
bool BST::RemoveNode(double v) {
	if (root == nullptr) {	//判断树是否为空
		return false;
	}
	Node* fp = root;	//检索指针
	Node* newSubRoot = nullptr;	//被删除结点所在子树的新根
	std::stack<Node*> path;	//回溯路径
	std::stack<int> direction;	//回溯方向，用于更新平衡后结点连接
	while (true) {
		if (v < fp->value) {	//检查左
			if (fp->left != nullptr) {
				path.push(fp);	//路径入栈
				direction.push(0);
				fp = fp->left;
			}
			else {
				return false;
			}
		}
		else if (v > fp->value) {	//检查右
			if (fp->right != nullptr) {
				path.push(fp);	//路径入栈
				direction.push(1);
				fp = fp->right;
			}
			else {
				return false;
			}
		}
		//找到目标结点的时候，路径栈和方向栈元素数相同，因为目标结点没有入栈
		//找到目标结点
		else {	
			int lh = 0, rh = 0;
			//检查是否为根
			bool is_root = false;
			if (fp == root)
				is_root = true;

			//记录左右孩子高度
			if (fp->left != nullptr)
				lh = fp->left->height;
			if (fp->right != nullptr)
				rh = fp->right->height;
			//删除结点并更新平衡
			//没有孩子
			if (lh == 0 && rh == 0) {
				delete fp;
				if (is_root) {
					root = nullptr;
					return true;
				}
				//更新旧根父结点孩子状态在循环外执行
				break;
			}
			//有一个孩子	
			else if (lh == 0 || rh == 0) {
				if (rh == 0) {
					newSubRoot = fp->left;
					delete fp;
					if (is_root) {
						root = newSubRoot;
						return true;
					}
					break;
				}
				else {
					newSubRoot = fp->right;
					delete fp;
					if (is_root) {
						root = newSubRoot;
						return true;
					}
					break;
				}
			}
			//有两个孩子
			else{
				newSubRoot = fp;
				Node* newFather = nullptr;
				std::stack<Node*> tempPath;//记录子树回溯路径
				std::stack<int> tempDir;//记录子树回溯方向
				
				int lh = 0, rh = 0;
				if (fp->left != nullptr)lh = fp->left->height;
				if (fp->right != nullptr)rh = fp->right->height;
				if (lh > rh) {//左边重
					newSubRoot = fp->left;
					while (newSubRoot->right != nullptr) {//寻找左子树最大结点
						newFather = newSubRoot;
						tempPath.push(newFather);
						tempDir.push(1);
						newSubRoot = newSubRoot->right;
					}
					
					newSubRoot->right = fp->right;//新根接管旧根的右孩子

					if (newSubRoot != fp->left) {//情况3.1，新根不是旧根的左孩子
						tempDir.pop();//删除多余的一个方向
						newFather->right = newSubRoot->left;//新根父亲接管新根的左孩子	
						Node* np = CheckBalance(tempPath, tempDir);
						if (np == nullptr)return false;//发生意外
						newSubRoot->left = np;//新根接管重平衡后的旧根左孩子
					}
					break;
				}
				else {//右边重
					newSubRoot = fp->right;
					while (newSubRoot->left != nullptr) {//寻找右子树最小结点
						newFather = newSubRoot;
						tempPath.push(newFather);
						tempDir.push(0);   // 向左走，方向为0
						newSubRoot = newSubRoot->left;
					}

					newSubRoot->left = fp->left;   // 新根接管旧根的左孩子

					if (newSubRoot != fp->right) { // 新根不是旧根的右孩子
						tempDir.pop();             // 删除多余的一个方向
						newFather->left = newSubRoot->right; // 新根父亲接管新根的右孩子
						Node* np = CheckBalance(tempPath, tempDir);
						if (np == nullptr) return false;
						newSubRoot->right = np;    // 新根接管重平衡后的旧根右孩子
					}
					break;
				}
			}
		}
	}
	if (path.empty()) {
		root = newSubRoot;//删除根的时候路径一定是空的
		return true;
	}

	//更新旧根父结点孩子状态，此时会取出direction中多余的一个值，作为旧根的来时方向
	int dir = direction.top();
	fp = path.top();
	direction.pop();
	if (dir)
		fp->right = newSubRoot;
	else
		fp->left = newSubRoot;
	//重平衡旧根往上的路径
	
	fp = CheckBalance(path, direction);
	if (fp == nullptr)return false;
	root = fp;
	return true;
}
//查找结点
Node* BST::FindNode(double v) {
	Node* fp = root;	//检索指针
	//加入新节点
	while (fp != nullptr) {
		if (v < fp->value)
			fp = fp->left;
		else if (v > fp->value)
			fp = fp->right;
		else
			break;
	}
	return fp;
}
//层级输出树
bool BST::ShowTree() {
	if (root == nullptr) {
		std::cout << "Tree is empty" << std::endl;
		return false;
	}

	std::queue<Node*> q;
	Node* fp;
	int curNum = 1, nextNum = 0;
	q.push(root);
	while (!q.empty()) {
		fp = q.front();
		q.pop();
		curNum--;
		std::cout << fp->value;

		if (fp->left != nullptr) {
			q.push(fp->left);
			nextNum++;
		}
		if (fp->right != nullptr) {
			q.push(fp->right);
			nextNum++;
		}

		if (!curNum) {
			std::cout << std::endl;
			curNum = nextNum;
			nextNum = 0;
		}
		else
			std::cout << ' ';
	}
	std::cout << std::endl;
	return true;
}
//判断空
bool BST::IsEmpty() {
	if (root == nullptr)return true;
	return false;
}
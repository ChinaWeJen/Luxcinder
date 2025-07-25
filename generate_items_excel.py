import os
import re
from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill, Border, Side, Alignment
from openpyxl.utils import get_column_letter

# 颜色定义
COLORS = {
    'damage': 'FFFF0000',  # 红色 - 伤害相关
    'defense': 'FF0000FF', # 蓝色 - 防御相关
    'speed': 'FF00FF00',   # 绿色 - 速度相关
    'effect': 'FF800080',  # 紫色 - 特殊效果
    'material': 'FFFFA500',# 橙色 - 合成材料
    'rare_0': 'FFB0B0B0', # 灰色 - 普通
    'rare_1': 'FF87CEEB', # 天蓝 - 白色
    'rare_2': 'FF32CD32', # 绿色
    'rare_3': 'FF4169E1', # 蓝色
    'rare_4': 'FFFF69B4', # 粉色
    'rare_5': 'FFFF8C00', # 橙色
    'rare_6': 'FFFF0000', # 红色
    'rare_7': 'FF9932CC', # 紫色
    'default': 'FFFFFFFF'  # 白色 - 默认
}

# 边框样式定义
thin_border = Border(
    left=Side(style='thin'),
    right=Side(style='thin'),
    top=Side(style='thin'),
    bottom=Side(style='thin')
)

# 稀有度对照表
RARITY_MAP = {
    '-1': '无',
    '0': '普通(灰色)',
    '1': '白色',
    '2': '绿色',
    '3': '蓝色',
    '4': '粉色',
    '5': '橙色',
    '6': '红色',
    '7': '紫色',
    '8': '青柠',
    '9': '黄色',
    '10': '青色',
    '11': '纯红'
}

# 初始化Excel工作簿
wb = Workbook()
ws_items = wb.active
ws_items.title = "物品总览"
ws_rarity = wb.create_sheet("稀有度分类")
ws_price = wb.create_sheet("价格区间")
ws_ids = wb.create_sheet("ID索引")

# 设置物品总览表头
item_headers = [
    "物品名称", "分类", "ID", 
    "基础属性(大小/堆叠)", "价格", 
    "稀有度", "伤害值", 
    "暴击率", "击退值",
    "攻击方式", "特殊效果", 
    "详细合成表", "备注"
]

# 分类颜色映射
CATEGORY_COLORS = {
    "武器": "FFE6B8B7",  # 浅红色
    "饰品": "FFB8D1E6",  # 浅蓝色
    "材料": "FFE6D1B8",  # 浅橙色
    "盔甲": "FFB8E6C3",  # 浅绿色
    "其他": "FFE6E6E6"   # 浅灰色
}

# 写入物品总览表头
for col_num, header in enumerate(item_headers, 1):
    cell = ws_items.cell(row=1, column=col_num, value=header)
    cell.font = Font(bold=True)
    cell.fill = PatternFill("solid", fgColor="FFD3D3D3")
    cell.border = thin_border

# 写入稀有度分类表头
rarity_headers = ["稀有度ID", "稀有度名称", "物品数量", "示例物品"]
for col_num, header in enumerate(rarity_headers, 1):
    cell = ws_rarity.cell(row=1, column=col_num, value=header)
    cell.font = Font(bold=True)
    cell.fill = PatternFill("solid", fgColor="FFD3D3D3")
    cell.border = thin_border

# 写入价格区间表头
price_headers = ["价格区间", "物品数量", "示例物品"]
for col_num, header in enumerate(price_headers, 1):
    cell = ws_price.cell(row=1, column=col_num, value=header)
    cell.font = Font(bold=True)
    cell.fill = PatternFill("solid", fgColor="FFD3D3D3")
    cell.border = thin_border

# 写入ID索引表头
id_headers = ["物品ID", "物品名称", "分类"]
for col_num, header in enumerate(id_headers, 1):
    cell = ws_ids.cell(row=1, column=col_num, value=header)
    cell.font = Font(bold=True)
    cell.fill = PatternFill("solid", fgColor="FFD3D3D3")
    cell.border = thin_border

def scan_item_files(root_dir):
    """扫描Items目录下的所有.cs文件"""
    item_files = []
    for root, _, files in os.walk(root_dir):
        for file in files:
            if file.endswith('.cs') and not file.endswith('Designer.cs'):
                full_path = os.path.join(root, file)
                # 从路径中提取分类，如Accessory/Weapon等
                rel_path = os.path.relpath(full_path, root_dir)
                category = rel_path.split(os.sep)[0] if os.sep in rel_path else "其他"
                item_files.append((full_path, category))
    return item_files

def parse_item_properties(file_path):
    """解析物品属性"""
    with open(file_path, 'r', encoding='utf-8') as f:
        content = f.read()
    
    # 提取类名作为物品名称
    class_match = re.search(r'class (\w+) : ModItem', content)
    item_name = class_match.group(1) if class_match else os.path.basename(file_path).replace('.cs', '')
    
    # 提取基础属性
    props = {
        'name': item_name,
        'damage': 0,
        'crit': 0,
        'knockback': 0,
        'useStyle': '无'
    }
    
    # 解析SetDefaults部分
    defaults_match = re.search(r'SetDefaults\(\)\s*{([^}]*)}', content, re.DOTALL)
    if defaults_match:
        defaults_content = defaults_match.group(1)
        
        # 提取稀有度
        rare_match = re.search(r'Item\.rare\s*=\s*ItemRarityID\.(\w+)', defaults_content)
        if rare_match:
            props['rarity'] = rare_match.group(1)
        
        # 提取价格
        value_match = re.search(r'Item\.value\s*=\s*(\d+)', defaults_content)
        if value_match:
            props['value'] = int(value_match.group(1))
        
        # 提取大小
        width_match = re.search(r'Item\.width\s*=\s*(\d+)', defaults_content)
        height_match = re.search(r'Item\.height\s*=\s*(\d+)', defaults_content)
        if width_match and height_match:
            props['size'] = f"{width_match.group(1)}x{height_match.group(1)}"
        
        # 提取堆叠数量
        stack_match = re.search(r'Item\.maxStack\s*=\s*(\d+)', defaults_content)
        if stack_match:
            props['stack'] = int(stack_match.group(1))
            
        # 提取伤害属性
        damage_match = re.search(r'Item\.damage\s*=\s*(\d+)', defaults_content)
        if damage_match:
            props['damage'] = int(damage_match.group(1))
            
        # 提取暴击率
        crit_match = re.search(r'Item\.crit\s*=\s*(\d+)', defaults_content)
        if crit_match:
            props['crit'] = int(crit_match.group(1))
            
        # 提取击退值
        knock_match = re.search(r'Item\.knockBack\s*=\s*([\d.]+)', defaults_content)
        if knock_match:
            props['knockback'] = float(knock_match.group(1))
            
        # 提取攻击方式
        style_match = re.search(r'Item\.useStyle\s*=\s*ItemUseStyleID\.(\w+)', defaults_content)
        if style_match:
            props['useStyle'] = style_match.group(1)
    
    # 解析特殊效果
    effects_match = re.search(r'UpdateAccessory\([^)]*\)\s*{([^}]*)}', content, re.DOTALL)
    if effects_match:
        effects = []
        effect_lines = effects_match.group(1).split('\n')
        for line in effect_lines:
            line = line.strip()
            if line and not line.startswith('//'):
                effects.append(line)
        props['effects'] = '\n'.join(effects) if effects else "无特殊效果"
    else:
        props['effects'] = "无特殊效果"
    
    # 解析合成配方
    recipe_match = re.search(r'AddRecipes\(\)\s*{([^}]*)}', content, re.DOTALL)
    if recipe_match:
        recipes = []
        recipe_lines = recipe_match.group(1).split('\n')
        for line in recipe_lines:
            if '.AddIngredient' in line:
                ing_match = re.search(r'AddIngredient\(([^)]*)', line)
                if ing_match:
                    recipes.append(ing_match.group(1))
        props['recipe'] = '\n'.join(recipes) if recipes else "无合成配方"
    else:
        props['recipe'] = "无合成配方"
    
    return props

def format_price(value):
    """将铜币值转换为可读格式"""
    if not value:
        return "无价值"
    
    platinum = value // 10000
    gold = (value % 10000) // 100
    silver = (value % 100) // 1
    copper = value % 1
    
    parts = []
    if platinum > 0:
        parts.append(f"{platinum}铂金")
    if gold > 0:
        parts.append(f"{gold}金")
    if silver > 0:
        parts.append(f"{silver}银")
    if copper > 0 or not parts:
        parts.append(f"{copper}铜")
    
    return ' '.join(parts)

def get_price_range(value):
    """获取价格区间分类"""
    if not value:
        return "无价值"
    if value < 100:
        return "0-99铜"
    elif value < 1000:
        return "1银-9银99铜"
    elif value < 10000:
        return "10银-99银99铜"
    elif value < 100000:
        return "1金-9金99银"
    else:
        return "10金以上"

# 扫描并解析物品文件
items_dir = os.path.join('Content', 'Items')
item_files = scan_item_files(items_dir)
items_data = []
rarity_stats = {}
price_stats = {}

for file_path, category in item_files:
    try:
        item_props = parse_item_properties(file_path)
        item_props['category'] = category
        
        # 统计稀有度
        rarity = item_props.get('rarity', '0')
        rarity_stats.setdefault(rarity, []).append(item_props['name'])
        
        # 统计价格区间
        value = item_props.get('value', 0)
        price_range = get_price_range(value)
        price_stats.setdefault(price_range, []).append(item_props['name'])
        
        items_data.append(item_props)
    except Exception as e:
        print(f"解析文件 {file_path} 时出错: {e}")

# 填充物品总览表
for row_num, item in enumerate(items_data, 2):
    # 应用分类背景色
    category_color = CATEGORY_COLORS.get(item['category'], CATEGORY_COLORS['其他'])
    
    # 物品名称
    cell = ws_items.cell(row=row_num, column=1, value=item['name'])
    cell.fill = PatternFill("solid", fgColor=category_color)
    
    # 分类
    cell = ws_items.cell(row=row_num, column=2, value=item['category'])
    cell.fill = PatternFill("solid", fgColor=category_color)
    
    # ID (使用行号作为临时ID)
    ws_items.cell(row=row_num, column=3, value=row_num-1)
    
    # 基础属性
    base_props = []
    if 'size' in item:
        base_props.append(f"大小: {item['size']}")
    if 'stack' in item:
        base_props.append(f"堆叠: {item['stack']}")
    ws_items.cell(row=row_num, column=4, value='\n'.join(base_props))
    
    # 价格
    price = format_price(item.get('value'))
    ws_items.cell(row=row_num, column=5, value=price)
    
    # 稀有度
    rarity_id = item.get('rarity', '0')
    if rarity_id in RARITY_MAP:
        rarity_name = RARITY_MAP[rarity_id]
    else:
        rarity_name = f"未知({rarity_id})"
        rarity_id = '0'  # 使用默认稀有度
    
    cell = ws_items.cell(row=row_num, column=6, value=rarity_name)
    cell.fill = PatternFill("solid", fgColor=COLORS.get(f'rare_{rarity_id}', COLORS['default']))
    
    # 伤害值
    ws_items.cell(row=row_num, column=7, value=item.get('damage', 0))
    
    # 暴击率
    ws_items.cell(row=row_num, column=8, value=f"{item.get('crit', 0)}%")
    
    # 击退值
    ws_items.cell(row=row_num, column=9, value=item.get('knockback', 0))
    
    # 攻击方式
    ws_items.cell(row=row_num, column=10, value=item.get('useStyle', '无'))
    
    # 特殊效果
    ws_items.cell(row=row_num, column=11, value=item.get('effects', ''))
    
    # 详细合成配方
    recipe = item.get('recipe', '')
    if recipe:
        recipe = recipe.replace('ModContent.ItemType<', '').replace('>()', '')
    ws_items.cell(row=row_num, column=12, value=recipe)
    
    # 备注
    notes = []
    if item['damage'] > 50:
        notes.append("高伤害")
    if item.get('crit', 0) > 10:
        notes.append("高暴击")
    ws_items.cell(row=row_num, column=13, value=', '.join(notes))

# 填充稀有度分类表
for row_num, (rarity_id, items) in enumerate(rarity_stats.items(), 2):
    ws_rarity.cell(row=row_num, column=1, value=rarity_id)
    ws_rarity.cell(row=row_num, column=2, value=RARITY_MAP.get(rarity_id, '未知'))
    ws_rarity.cell(row=row_num, column=3, value=len(items))
    ws_rarity.cell(row=row_num, column=4, value=', '.join(items[:3]) + ('等' if len(items)>3 else ''))

# 填充价格区间表
for row_num, (price_range, items) in enumerate(price_stats.items(), 2):
    ws_price.cell(row=row_num, column=1, value=price_range)
    ws_price.cell(row=row_num, column=2, value=len(items))
    ws_price.cell(row=row_num, column=3, value=', '.join(items[:3]) + ('等' if len(items)>3 else ''))

# 填充ID索引表
for row_num, item in enumerate(items_data, 2):
    ws_ids.cell(row=row_num, column=1, value=row_num-1)  # ID
    ws_ids.cell(row=row_num, column=2, value=item['name'])  # 名称
    ws_ids.cell(row=row_num, column=3, value=item['category'])  # 分类

# 调整列宽
for sheet in wb.worksheets:
    for col in sheet.columns:
        max_length = 0
        column = col[0].column_letter
        for cell in col:
            try:
                if len(str(cell.value)) > max_length:
                    max_length = len(str(cell.value))
            except:
                pass
        adjusted_width = (max_length + 2) * 1.2
        sheet.column_dimensions[column].width = adjusted_width

# 保存文件
wb.save("mod_items.xlsx")
print(f"成功生成Excel文件，共统计{len(items_data)}个物品")
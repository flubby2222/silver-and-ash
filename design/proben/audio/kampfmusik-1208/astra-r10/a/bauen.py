from pathlib import Path
import sys
sys.dont_write_bytecode=True
folder=Path(__file__).resolve().parent
sys.path.insert(0,str(folder.parent))
from partitur import build
if __name__=='__main__': build(folder)
